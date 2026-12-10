import pytest

import hogwarts_quiz_backend.api.v1.rooms as rooms_module
from hogwarts_quiz_backend import models


async def _create_room(client) -> dict:
    response = await client.post("/api/v1/rooms/")
    assert response.status_code == 200
    return response.json()


async def _join(client, pin: str, nickname: str = "Harry", house: str = "Gryffindor"):
    return await client.post(
        f"/api/v1/rooms/{pin}/join",
        json={"nickname": nickname, "house": house},
    )


async def test_create_room_returns_six_digit_pin(client):
    data = await _create_room(client)
    assert len(data["pin"]) == 6
    assert data["pin"].isdigit()
    assert isinstance(data["room_id"], int)


async def test_create_room_retries_on_pin_collision(client, session_factory, monkeypatch):
    async with session_factory() as session:
        session.add(models.Room(pin_code="123456", status=models.RoomStatus.WAITING))
        await session.commit()

    pins = iter(["123456", "654321"])
    monkeypatch.setattr(rooms_module.random, "randint", lambda a, b: next(pins))

    response = await client.post("/api/v1/rooms/")
    assert response.status_code == 200
    assert response.json()["pin"] == "654321"


async def test_join_room_success(client):
    room = await _create_room(client)
    response = await _join(client, room["pin"])

    assert response.status_code == 200
    body = response.json()
    assert isinstance(body["player_id"], int)
    assert body["message"] == "Joined successfully"


async def test_join_room_not_found(client):
    response = await _join(client, "000000")
    assert response.status_code == 404
    assert response.json()["detail"] == "ROOM_NOT_FOUND"


async def test_join_room_forbidden_when_game_started(client, session_factory):
    room = await _create_room(client)

    async with session_factory() as session:
        db_room = await session.get(models.Room, room["room_id"])
        db_room.status = models.RoomStatus.IN_PROGRESS
        await session.commit()

    response = await _join(client, room["pin"])
    assert response.status_code == 403
    assert response.json()["detail"] == "FORBIDDEN_ACTION"


async def test_join_room_nickname_taken(client):
    room = await _create_room(client)
    assert (await _join(client, room["pin"], "Harry")).status_code == 200

    response = await _join(client, room["pin"], "Harry", house="Slytherin")
    assert response.status_code == 409
    assert response.json()["detail"] == "NICKNAME_TAKEN"


async def test_leaderboard_sorted_by_score(client, session_factory):
    room = await _create_room(client)

    async with session_factory() as session:
        session.add_all([
            models.Player(room_id=room["room_id"], nickname="Ron", house="Gryffindor", total_score=100),
            models.Player(room_id=room["room_id"], nickname="Draco", house="Slytherin", total_score=300),
            models.Player(room_id=room["room_id"], nickname="Luna", house="Ravenclaw", total_score=200),
        ])
        await session.commit()

    response = await client.get(f"/api/v1/rooms/{room['pin']}/leaderboard")
    assert response.status_code == 200
    leaderboard = response.json()["leaderboard"]

    assert [entry["nickname"] for entry in leaderboard] == ["Draco", "Luna", "Ron"]
    assert [entry["rank"] for entry in leaderboard] == [1, 2, 3]
    assert leaderboard[0]["score"] == 300


async def test_leaderboard_room_not_found(client):
    response = await client.get("/api/v1/rooms/000000/leaderboard")
    assert response.status_code == 404
    assert response.json()["detail"] == "ROOM_NOT_FOUND"
