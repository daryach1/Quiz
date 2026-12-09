# src/hogwarts_quiz_backend/database.py
from sqlalchemy.ext.asyncio import create_async_engine, async_sessionmaker, AsyncSession
from sqlalchemy.orm import declarative_base

# Для локальной разработки можно использовать SQLite, для Docker - PostgreSQL
DATABASE_URL = "postgresql+asyncpg://postgres:postgres@db:5432/hogwarts_db"

engine = create_async_engine(DATABASE_URL, echo=False)
AsyncSessionLocal = async_sessionmaker(engine, class_=AsyncSession, expire_on_commit=False)
Base = declarative_base()

async def get_db():
    async with AsyncSessionLocal() as session:
        yield session