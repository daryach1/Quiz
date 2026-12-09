import random
from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy.ext.asyncio import AsyncSession
from sqlalchemy.future import select

from ...core.database import get_db
from ... import models, schemas

router = APIRouter()

@router.post("/", response_model=schemas.RoomCreateResponse)
async def create_room(db: AsyncSession = Depends(get_db)):
    while True:
        pin = str(random.randint(100000, 999999))
        result = await db.execute(select(models.Room).where(models.Room.pin_code == pin))
        if not result.scalars().first():
            break
            
    new_room = models.Room(pin_code=pin, status=models.RoomStatus.WAITING)
    db.add(new_room)
    await db.commit()
    await db.refresh(new_room)
    return {"pin": new_room.pin_code, "room_id": new_room.id}

@router.post("/{pin}/join")
async def join_room(pin: str, req: schemas.JoinRoomRequest, db: AsyncSession = Depends(get_db)):
    result = await db.execute(select(models.Room).where(models.Room.pin_code == pin))
    room = result.scalars().first()
    
    if not room:
        raise HTTPException(status_code=404, detail="ROOM_NOT_FOUND")
    
    if room.status != models.RoomStatus.WAITING:
        raise HTTPException(status_code=403, detail="FORBIDDEN_ACTION")
        
    result = await db.execute(select(models.Player).where(
        models.Player.room_id == room.id, 
        models.Player.nickname == req.nickname
    ))
    if result.scalars().first():
        raise HTTPException(status_code=409, detail="NICKNAME_TAKEN")

    new_player = models.Player(room_id=room.id, nickname=req.nickname, house=req.house)
    db.add(new_player)
    await db.commit()
    await db.refresh(new_player)
    return {"player_id": new_player.id, "message": "Joined successfully"}

@router.get("/{pin}/leaderboard")
async def get_leaderboard(pin: str, db: AsyncSession = Depends(get_db)):
    result = await db.execute(select(models.Room).where(models.Room.pin_code == pin))
    room = result.scalars().first()
    if not room:
        raise HTTPException(status_code=404, detail="ROOM_NOT_FOUND")
        
    result = await db.execute(
        select(models.Player)
        .where(models.Player.room_id == room.id)
        .order_by(models.Player.total_score.desc())
    )
    players = result.scalars().all()
    
    return {"leaderboard": [
        {"rank": i+1, "nickname": p.nickname, "house": p.house, "score": p.total_score}
        for i, p in enumerate(players)
    ]}