import json
from fastapi import APIRouter, WebSocket, WebSocketDisconnect
from .manager import manager
from ...services import game_logic

router = APIRouter()


def _safe_parse(raw: str) -> dict | None:
    try:
        data = json.loads(raw)
        return data if isinstance(data, dict) else None
    except json.JSONDecodeError:
        return None


@router.websocket("/host/{pin}")
async def ws_host(websocket: WebSocket, pin: str):
    await manager.connect_host(websocket, pin)
    try:
        while True:
            raw = await websocket.receive_text()
            data = _safe_parse(raw)
            if not data:
                await websocket.send_json({
                    "event": "error",
                    "data": {"code": "BAD_REQUEST", "message": "Invalid JSON"},
                })
                continue
            if data.get("event") == "start_game":
                await game_logic.start_game(pin)
    except WebSocketDisconnect:
        await manager.disconnect(pin)


@router.websocket("/player/{pin}/{player_id}")
async def ws_player(websocket: WebSocket, pin: str, player_id: int):
    await manager.connect_player(websocket, pin, player_id)
    try:
        while True:
            raw = await websocket.receive_text()
            data = _safe_parse(raw)
            if not data:
                await manager.send_personal(
                    pin, player_id,
                    {"event": "error", "data": {"code": "BAD_REQUEST", "message": "Invalid JSON"}},
                )
                continue
            if data.get("event") == "submit_answer":
                payload = data.get("data", {})
                await game_logic.submit_answer(
                    pin=pin,
                    player_id=player_id,
                    question_id=payload.get("question_id"),
                    selected_option_id=payload.get("selected_option_id"),
                )
    except WebSocketDisconnect:
        await manager.disconnect(pin, player_id)