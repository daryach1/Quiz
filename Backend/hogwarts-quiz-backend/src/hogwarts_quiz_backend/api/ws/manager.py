from fastapi import WebSocket
from typing import Dict, Optional


class ConnectionManager:
    def __init__(self):
        self.active_rooms: Dict[str, dict] = {}

    def _ensure_room(self, pin: str):
        if pin not in self.active_rooms:
            self.active_rooms[pin] = {"host": None, "players": {}}

    async def connect_host(self, websocket: WebSocket, pin: str):
        await websocket.accept()
        self._ensure_room(pin)
        self.active_rooms[pin]["host"] = websocket

    async def connect_player(self, websocket: WebSocket, pin: str, player_id: int):
        await websocket.accept()
        self._ensure_room(pin)                       # ← создаём комнату, если её нет
        self.active_rooms[pin]["players"][player_id] = websocket
        await self._broadcast_player_count(pin)

    async def disconnect(self, pin: str, player_id: Optional[int] = None):
        if pin not in self.active_rooms:
            return
        if player_id is not None:
            self.active_rooms[pin]["players"].pop(player_id, None)
            await self._broadcast_player_count(pin)
        else:
            self.active_rooms[pin]["host"] = None

    async def _broadcast_player_count(self, pin: str):
        await self.broadcast_to_room(
            pin,
            {"event": "player_count", "data": {"count": self.player_count(pin)}},
        )

    async def send_personal(self, pin: str, player_id: int, message: dict):
        """Отправить сообщение конкретному игроку (для ошибок 429/410)."""
        if pin not in self.active_rooms:
            return
        ws = self.active_rooms[pin]["players"].get(player_id)
        if ws:
            try:
                await ws.send_json(message)
            except Exception:
                self.active_rooms[pin]["players"].pop(player_id, None)

    async def broadcast_to_room(self, pin: str, message: dict):
        """Отправить сообщение ведущему и всем игрокам."""
        if pin not in self.active_rooms:
            return

        room = self.active_rooms[pin]

        host = room["host"]
        if host:
            try:
                await host.send_json(message)
            except Exception:
                room["host"] = None

        # Игроки (удаляем мёртвые сокеты по ходу)
        dead_players = []
        for player_id, ws in list(room["players"].items()):
            try:
                await ws.send_json(message)
            except Exception:
                dead_players.append(player_id)
        for pid in dead_players:
            room["players"].pop(pid, None)

    def player_count(self, pin: str) -> int:
        """Сколько игроков сейчас в комнате (для проверки «все ответили»)."""
        if pin not in self.active_rooms:
            return 0
        return len(self.active_rooms[pin]["players"])


manager = ConnectionManager()