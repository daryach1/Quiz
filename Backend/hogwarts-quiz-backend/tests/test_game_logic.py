import time
from unittest.mock import AsyncMock

import pytest
from sqlalchemy import select

import hogwarts_quiz_backend.services.game_logic as game_logic
from hogwarts_quiz_backend import models


class FakeManager:
    def __init__(self):
        self.broadcasts = []
        self.personal = []

    async def broadcast_to_room(self, pin, message):
        self.broadcasts.append((pin, message))

    async def send_personal(self, pin, player_id, message):
        self.personal.append((pin, player_id, message))


class FakeTask:
    def __init__(self, done=False):
        self._done = done
        self.cancelled = False

    def done(self):
        return self._done

    def cancel(self):
        self.cancelled = True


class FakeAsyncio:
    def __init__(self):
        self.sleep = AsyncMock()
        self.created_tasks = []
        self.current = None

    def create_task(self, coro):
        if hasattr(coro, "close"):
            coro.close()
        task = FakeTask()
        self.created_tasks.append(task)
        return task

    def current_task(self):
        return self.current


@pytest.fixture
def fake_manager(monkeypatch):
    manager = FakeManager()
    monkeypatch.setattr(game_logic, "manager", manager)
    return manager


@pytest.fixture
def patch_db(session_factory, monkeypatch):
    monkeypatch.setattr(game_logic, "AsyncSessionLocal", session_factory)
    return session_factory


@pytest.fixture
def fake_asyncio(monkeypatch):
    fake = FakeAsyncio()
    monkeypatch.setattr(game_logic, "asyncio", fake)
    return fake


def make_question(question_id=1, correct_id=1):
    return models.Question(
        id=question_id,
        text="Question?",
        options=["a", "b", "c"],
        correct_id=correct_id,
        difficulty=1,
    )


async def seed_room(session_factory, pin="123456", players=0, questions=0):
    async with session_factory() as session:
        room = models.Room(pin_code=pin, status=models.RoomStatus.WAITING)
        session.add(room)
        await session.flush()

        player_ids = []
        for index in range(players):
            player = models.Player(
                room_id=room.id,
                nickname=f"Player{index}",
                house="Gryffindor",
            )
            session.add(player)
            await session.flush()
            player_ids.append(player.id)

        question_ids = []
        for index in range(questions):
            question = models.Question(
                text=f"Question {index}?",
                options=["a", "b", "c"],
                correct_id=1,
                difficulty=1,
            )
            session.add(question)
            await session.flush()
            question_ids.append(question.id)

        await session.commit()
        return room.id, player_ids, question_ids


async def test_start_game_room_not_found(fake_manager, patch_db):
    await game_logic.start_game("000000")

    assert fake_manager.broadcasts == [
        ("000000", {"event": "error", "data": {"code": "ROOM_NOT_FOUND"}})
    ]
    assert "000000" not in game_logic.active_games


async def test_start_game_success(patch_db, fake_manager, monkeypatch):
    _, player_ids, _ = await seed_room(patch_db, players=2, questions=1)
    next_round = AsyncMock()
    monkeypatch.setattr(game_logic, "_next_round", next_round)

    await game_logic.start_game("123456")

    game = game_logic.active_games["123456"]
    assert game.total_players == 2
    assert len(game.questions) == 1
    next_round.assert_awaited_once_with("123456")

    async with patch_db() as session:
        room = await session.scalar(
            select(models.Room).where(models.Room.pin_code == "123456")
        )
        assert room.status == models.RoomStatus.IN_PROGRESS


async def test_next_round_broadcasts_question(fake_manager, fake_asyncio):
    question = make_question()
    game = game_logic.GameState("123456", [question], 2)
    game_logic.active_games["123456"] = game

    await game_logic._next_round("123456")

    event, data = fake_manager.broadcasts[0][1]["event"], fake_manager.broadcasts[0][1]["data"]
    assert event == "new_question"
    assert data["question_id"] == question.id
    assert data["question_number"] == 1
    assert data["total_questions"] == 1
    assert data["text"] == question.text
    assert data["options"][0] == {"id": 0, "text": "a"}
    assert data["time_limit_sec"] == game.time_limit
    assert game.answers == {}
    assert game.round_ending is False
    assert len(fake_asyncio.created_tasks) == 1
    assert game.timer_task is fake_asyncio.created_tasks[0]


async def test_round_timer_ends_round(fake_asyncio, monkeypatch):
    game = game_logic.GameState("123456", [make_question()], 1)
    game.timer_task = FakeTask()
    game_logic.active_games["123456"] = game
    end_round = AsyncMock()
    monkeypatch.setattr(game_logic, "_end_round", end_round)

    await game_logic._round_timer("123456", 20)

    fake_asyncio.sleep.assert_awaited_once_with(20)
    assert game.timer_task is None
    end_round.assert_awaited_once_with("123456")


async def test_submit_answer_last_player_ends_round(fake_manager, monkeypatch):
    game = game_logic.GameState("123456", [make_question()], 1)
    game.round_started_at = time.monotonic()
    game.timer_task = FakeTask()
    game_logic.active_games["123456"] = game
    end_round = AsyncMock()
    monkeypatch.setattr(game_logic, "_end_round", end_round)

    await game_logic.submit_answer("123456", 1, 1, 1)

    assert game.timer_task.cancelled is True
    end_round.assert_awaited_once_with("123456")


async def test_end_round_scores_players(patch_db, fake_manager, fake_asyncio, monkeypatch):
    room_id, player_ids, question_ids = await seed_room(
        patch_db, players=2, questions=1
    )
    async with patch_db() as session:
        question = await session.get(models.Question, question_ids[0])
        question.correct_id = 1
        await session.commit()

    game = game_logic.GameState("123456", [question], 2)
    game.answers = {
        player_ids[0]: {"option_id": 1, "elapsed": game.time_limit / 2},
        player_ids[1]: {"option_id": 0, "elapsed": 1.0},
    }
    game_logic.active_games["123456"] = game
    next_round = AsyncMock()
    monkeypatch.setattr(game_logic, "_next_round", next_round)

    await game_logic._end_round("123456")

    fake_asyncio.sleep.assert_awaited_once_with(5)
    next_round.assert_awaited_once_with("123456")
    assert game.current_idx == 1

    async with patch_db() as session:
        players = (
            await session.scalars(
                select(models.Player)
                .where(models.Player.room_id == room_id)
                .order_by(models.Player.id)
            )
        ).all()
        assert players[0].total_score == 750
        assert players[1].total_score == 0

        answers = (await session.scalars(select(models.PlayerAnswer))).all()
        assert len(answers) == 2
        assert {answer.is_correct for answer in answers} == {True, False}

    event, data = fake_manager.broadcasts[-1][1]["event"], fake_manager.broadcasts[-1][1]["data"]
    assert event == "round_result"
    assert data["correct_option_id"] == 1
    assert data["leaderboard"][0]["nickname"] == "Player0"
    assert data["leaderboard"][0]["score"] == 750


async def test_finish_game_marks_room_finished(patch_db, fake_manager):
    await seed_room(patch_db)
    game_logic.active_games["123456"] = game_logic.GameState("123456", [], 1)

    await game_logic._finish_game("123456")

    async with patch_db() as session:
        room = await session.scalar(
            select(models.Room).where(models.Room.pin_code == "123456")
        )
        assert room.status == models.RoomStatus.FINISHED

    assert fake_manager.broadcasts == [
        ("123456", {"event": "game_finished", "data": {}})
    ]
    assert "123456" not in game_logic.active_games


