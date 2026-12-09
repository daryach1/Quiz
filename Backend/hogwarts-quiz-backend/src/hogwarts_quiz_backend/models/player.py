from datetime import datetime
from typing import List, Optional
from sqlalchemy import String, Boolean, ForeignKey, Text, JSON, DateTime, Integer
from sqlalchemy.orm import Mapped, mapped_column, relationship
from sqlalchemy.sql import func
from ..core.database import Base

class Player(Base):
    __tablename__ = "players"

    id: Mapped[int] = mapped_column(primary_key=True, index=True)
    room_id: Mapped[int] = mapped_column(ForeignKey("rooms.id"), nullable=False)
    nickname: Mapped[str] = mapped_column(String(30), nullable=False)
    house: Mapped[str] = mapped_column(String(20), nullable=False)
    total_score: Mapped[int] = mapped_column(Integer, default=0)
    
    room: Mapped["Room"] = relationship(back_populates="players")
    answers: Mapped[List["PlayerAnswer"]] = relationship(back_populates="player", cascade="all, delete-orphan")