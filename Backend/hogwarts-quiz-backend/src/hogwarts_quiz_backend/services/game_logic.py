import asyncio
import time
from typing import Dict, List, Optional

from sqlalchemy import func, select

from ..core.database import AsyncSessionLocal
from .. import models
from ..api.ws.manager import manager


active_games: Dict[str, "GameState"] = {}


class GameState:
    def __init__(self, pin: str, questions: List[models.Question], total_players: int):
        self.pin = pin
        self.questions = questions
        self.current_idx = 0
        self.total_players = total_players
        self.time_limit = 20  # секунд на раунд
        self.round_started_at: float = 0.0
        self.answers: Dict[int, dict] = {}  # {player_id: {...}}
        self.timer_task: Optional[asyncio.Task] = None
        self.round_ending: bool = False

    @property
    def current_question(self) -> Optional[models.Question]:
        if self.current_idx < len(self.questions):
            return self.questions[self.current_idx]
        return None

    @property
    def time_elapsed(self) -> float:
        return time.monotonic() - self.round_started_at


async def start_game(pin: str):
    """Запуск игры ведущим: тянем вопросы, фиксируем число игроков."""
    async with AsyncSessionLocal() as db:
        room_result = await db.execute(
            select(models.Room).where(models.Room.pin_code == pin)
        )
        room = room_result.scalars().first()
        if not room:
            await manager.broadcast_to_room(
                pin, {"event": "error", "data": {"code": "ROOM_NOT_FOUND"}}
            )
            return

        q_result = await db.execute(
            select(models.Question).order_by(func.random()).limit(5)
        )
        questions = list(q_result.scalars().all())
        if not questions:
            await manager.broadcast_to_room(
                pin, {"event": "error", "data": {"code": "NO_QUESTIONS"}}
            )
            return

        p_result = await db.execute(
            select(func.count(models.Player.id)).where(models.Player.room_id == room.id)
        )
        total_players = p_result.scalar() or 0
        if total_players < 1:
            await manager.broadcast_to_room(
                pin, {"event": "error", "data": {"code": "NO_PLAYERS"}}
            )
            return

        room.status = models.RoomStatus.IN_PROGRESS
        await db.commit()

    active_games[pin] = GameState(pin, questions, total_players)
    await _next_round(pin)


async def _next_round(pin: str):
    game = active_games.get(pin)
    if not game:
        return

    question = game.current_question
    if not question:
        await _finish_game(pin)
        return

    game.answers.clear()
    game.round_ending = False
    game.round_started_at = time.monotonic()

    msg = {
        "event": "new_question",
        "data": {
            "question_id": question.id,
            "question_number": game.current_idx + 1,
            "total_questions": len(game.questions),
            "text": question.text,
            "options": [{"id": i, "text": opt} for i, opt in enumerate(question.options)],
            "time_limit_sec": game.time_limit,
        },
    }
    await manager.broadcast_to_room(pin, msg)

    game.timer_task = asyncio.create_task(_round_timer(pin, game.time_limit))


async def _round_timer(pin: str, seconds: int):
    await asyncio.sleep(seconds)
    game = active_games.get(pin)
    if game:
        game.timer_task = None
    await _end_round(pin)


async def submit_answer(pin: str, player_id: int, question_id: int, selected_option_id: int):
    """Приём ответа: проверяем таймер, дубли и считаем очки с бонусом за скорость."""
    game = active_games.get(pin)
    if not game:
        return

    if game.time_elapsed >= game.time_limit:
        await manager.send_personal(
            pin, player_id, {"event": "error", "data": {"code": "TIME_EXPIRED"}}
        )
        return

    if player_id in game.answers:
        await manager.send_personal(
            pin, player_id, {"event": "error", "data": {"code": "DUPLICATE_ANSWER"}}
        )
        return

    question = game.current_question
    if not question or question.id != question_id:
        return

    game.answers[player_id] = {
        "option_id": selected_option_id,
        "elapsed": game.time_elapsed,
    }

    if len(game.answers) >= game.total_players:
        if game.timer_task and not game.timer_task.done():
            game.timer_task.cancel()
        await _end_round(pin)


async def _end_round(pin: str):
    game = active_games.get(pin)
    if not game or game.round_ending:
        return
    game.round_ending = True

    current = asyncio.current_task()
    if game.timer_task and game.timer_task is not current and not game.timer_task.done():
        game.timer_task.cancel()

    question = game.current_question
    if not question:
        return

    BASE_POINTS = 500
    MAX_SPEED_BONUS = 500

    async with AsyncSessionLocal() as db:
        room_result = await db.execute(
            select(models.Room).where(models.Room.pin_code == pin)
        )
        room = room_result.scalars().first()
        if not room:
            return

        for player_id, answer in game.answers.items():
            is_correct = (answer["option_id"] == question.correct_id)
            points = 0

            if is_correct:
                speed_ratio = max(0.0, 1.0 - answer["elapsed"] / game.time_limit)
                points = BASE_POINTS + int(MAX_SPEED_BONUS * speed_ratio)

                p_result = await db.execute(
                    select(models.Player).where(models.Player.id == player_id)
                )
                player = p_result.scalars().first()
                if player:
                    player.total_score += points

            db.add(models.PlayerAnswer(
                player_id=player_id,
                question_id=question.id,
                is_correct=is_correct,
                points_earned=points,
            ))

        await db.commit()

        lb_result = await db.execute(
            select(models.Player)
            .where(models.Player.room_id == room.id)
            .order_by(models.Player.total_score.desc())
        )
        players = lb_result.scalars().all()
        leaderboard = [
            {"rank": i + 1, "nickname": p.nickname, "house": p.house, "score": p.total_score}
            for i, p in enumerate(players)
        ]

    await manager.broadcast_to_room(pin, {
        "event": "round_result",
        "data": {
            "correct_option_id": question.correct_id,
            "leaderboard": leaderboard,
        },
    })

    game.current_idx += 1
    await asyncio.sleep(5)
    await _next_round(pin)


async def _finish_game(pin: str):
    async with AsyncSessionLocal() as db:
        room_result = await db.execute(
            select(models.Room).where(models.Room.pin_code == pin)
        )
        room = room_result.scalars().first()
        if room:
            room.status = models.RoomStatus.FINISHED
            await db.commit()

    await manager.broadcast_to_room(pin, {"event": "game_finished", "data": {}})
    active_games.pop(pin, None)