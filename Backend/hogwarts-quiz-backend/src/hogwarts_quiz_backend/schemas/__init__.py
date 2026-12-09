from pydantic import BaseModel, Field
from typing import List, Optional

class JoinRoomRequest(BaseModel):
    nickname: str = Field(..., max_length=30)
    house: str = Field(..., max_length=20)

class RoomCreateResponse(BaseModel):
    pin: str
    room_id: int

class WSMessage(BaseModel):
    event: str
    data: dict

class SubmitAnswerData(BaseModel):
    room_pin: str
    player_id: int
    question_id: int
    selected_option_id: int