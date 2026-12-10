from hogwarts_quiz_backend.api.ws.manager import ConnectionManager


class FakeWebSocket:
    def __init__(self, fail: bool = False):
        self.accepted = False
        self.sent = []
        self.fail = fail

    async def accept(self):
        self.accepted = True

    async def send_json(self, message):
        if self.fail:
            raise RuntimeError("socket is closed")
        self.sent.append(message)


async def test_connect_host_and_player_creates_room():
    manager = ConnectionManager()
    host = FakeWebSocket()
    player_ws = FakeWebSocket()

    await manager.connect_host(host, "123456")
    await manager.connect_player(player_ws, "123456", 1)

    assert host.accepted and player_ws.accepted
    assert manager.active_rooms["123456"]["host"] is host
    assert manager.active_rooms["123456"]["players"][1] is player_ws
    assert manager.player_count("123456") == 1
    assert host.sent[-1] == {"event": "player_count", "data": {"count": 1}}
    assert player_ws.sent[-1] == {"event": "player_count", "data": {"count": 1}}


async def test_connect_player_broadcasts_updated_count():
    manager = ConnectionManager()
    host = FakeWebSocket()
    first = FakeWebSocket()
    second = FakeWebSocket()

    await manager.connect_host(host, "123456")
    await manager.connect_player(first, "123456", 1)
    await manager.connect_player(second, "123456", 2)

    assert host.sent[-1] == {"event": "player_count", "data": {"count": 2}}
    assert first.sent[-1] == {"event": "player_count", "data": {"count": 2}}
    assert second.sent[-1] == {"event": "player_count", "data": {"count": 2}}


async def test_disconnect_removes_host_and_player():
    manager = ConnectionManager()
    host = FakeWebSocket()
    player_ws = FakeWebSocket()

    await manager.connect_host(host, "111111")
    await manager.connect_player(player_ws, "111111", 7)
    await manager.disconnect("111111", 7)
    await manager.disconnect("111111")

    assert manager.active_rooms["111111"]["host"] is None
    assert manager.player_count("111111") == 0
    assert host.sent[-1] == {"event": "player_count", "data": {"count": 0}}


async def test_disconnect_unknown_room_is_noop():
    manager = ConnectionManager()
    await manager.disconnect("missing")
    assert "missing" not in manager.active_rooms


async def test_send_personal_unknown_room_is_noop():
    manager = ConnectionManager()
    await manager.send_personal("missing", 1, {"event": "x"})


async def test_send_personal_unknown_player_is_noop():
    manager = ConnectionManager()
    await manager.connect_host(FakeWebSocket(), "222222")
    await manager.send_personal("222222", 99, {"event": "x"})

    assert manager.active_rooms["222222"]["players"] == {}


async def test_send_personal_success():
    manager = ConnectionManager()
    player_ws = FakeWebSocket()
    await manager.connect_player(player_ws, "333333", 1)

    await manager.send_personal("333333", 1, {"event": "error"})

    assert player_ws.sent[-1] == {"event": "error"}


async def test_send_personal_removes_dead_socket():
    manager = ConnectionManager()
    player_ws = FakeWebSocket(fail=True)
    await manager.connect_player(player_ws, "444444", 1)

    await manager.send_personal("444444", 1, {"event": "error"})

    assert 1 not in manager.active_rooms["444444"]["players"]


async def test_broadcast_unknown_room_is_noop():
    manager = ConnectionManager()
    await manager.broadcast_to_room("missing", {"event": "x"})


async def test_broadcast_sends_to_host_and_players_and_drops_dead():
    manager = ConnectionManager()
    host = FakeWebSocket(fail=True)
    alive = FakeWebSocket()
    dead = FakeWebSocket(fail=True)

    await manager.connect_host(host, "555555")
    await manager.connect_player(alive, "555555", 1)
    await manager.connect_player(dead, "555555", 2)

    await manager.broadcast_to_room("555555", {"event": "new_question"})

    assert manager.active_rooms["555555"]["host"] is None
    assert alive.sent[-1] == {"event": "new_question"}
    assert 2 not in manager.active_rooms["555555"]["players"]
    assert manager.player_count("555555") == 1


def test_player_count_unknown_room_is_zero():
    manager = ConnectionManager()
    assert manager.player_count("missing") == 0
