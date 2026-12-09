# src/hogwarts_quiz_backend/seed.py
import asyncio
from sqlalchemy.future import select
from .database import AsyncSessionLocal, engine, Base
from ..models import Question

QUESTIONS = [
    {
        "text": "Какое заклинание используется для защиты от дементоров?",
        "options": ["Экспеллиармус", "Экспекто Патронум", "Люмос Максима", "Вингардиум Левиоса"],
        "correct_id": 1,
        "difficulty": 1
    },
    {
        "text": "Кто является директором Хогвартса на момент начала первого курса Гарри?",
        "options": ["Северус Снегг", "Минерва Макгонагалл", "Альбус Дамблдор", "Гораций Слизнорт"],
        "correct_id": 2,
        "difficulty": 1
    },
    {
        "text": "Какой факультет носит цвета зеленый и серебряный?",
        "options": ["Гриффиндор", "Когтевран", "Пуффендуй", "Слизерин"],
        "correct_id": 3,
        "difficulty": 1
    },
    {
        "text": "Как зовут домового эльфа семьи Малфоев?",
        "options": ["Кричер", "Добби", "Винки", "Тук"],
        "correct_id": 1,
        "difficulty": 2
    },
    {
        "text": "Какое животное является символом Гриффиндора?",
        "options": ["Барсук", "Змея", "Орел", "Лев"],
        "correct_id": 3,
        "difficulty": 1
    }
]

async def seed_db():
    async with engine.begin() as conn:
        await conn.run_sync(Base.metadata.create_all)
        
    async with AsyncSessionLocal() as session:
        result = await session.execute(select(Question))
        if result.scalars().first():
            print("Вопросы уже есть в базе. Пропускаем.")
            return

        for q_data in QUESTIONS:
            session.add(Question(**q_data))
        
        await session.commit()
        print(f"Успешно добавлено {len(QUESTIONS)} вопросов!")

if __name__ == "__main__":
    asyncio.run(seed_db())