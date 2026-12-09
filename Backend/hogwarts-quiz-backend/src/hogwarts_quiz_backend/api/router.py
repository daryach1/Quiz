from fastapi import APIRouter
from .v1 import rooms
from .ws import endpoints as ws_endpoints

# Главный роутер API
api_router = APIRouter()

# Подключаем REST v1
api_router.include_router(rooms.router, prefix="/v1/rooms", tags=["Rooms (REST)"])

# Подключаем WebSocket
api_router.include_router(ws_endpoints.router, prefix="/ws", tags=["WebSockets"])