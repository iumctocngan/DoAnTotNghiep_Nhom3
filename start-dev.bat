@echo off
title CMS Edu Fullstack Development Starter
echo ========================================================
echo   CMS EDU - DANG KHOI DONG TOAN BO HE THONG
echo ========================================================
echo.

echo [1/5] Kiem tra va khoi dong Qdrant Vector DB (Port 6333)...
docker compose -f %~dp0module-ai\module2-rag\compose.yaml up -d

echo [2/5] Khoi dong Module 2 - RAG Service (Port 8000)...
start "CMS Edu - Module 2 RAG (Port 8000)" cmd /k "cd /d %~dp0module-ai\module2-rag && call .venv\Scripts\activate.bat && cd src && python -m uvicorn main:app --host 0.0.0.0 --port 8000"

echo [3/5] Khoi dong Module 3 - AI Service (Port 8001)...
start "CMS Edu - Module 3 AI Service (Port 8001)" cmd /k "cd /d %~dp0module3 && set "DEBUG=true" && set "PYTHONUTF8=1" && call .venv\Scripts\activate.bat && python -m uvicorn ai_service.main:app --app-dir . --host 127.0.0.1 --port 8001"

echo [4/5] Khoi dong Backend Core .NET (Port 5151)...
start "CMS Edu - Backend (Port 5151)" cmd /k "cd /d %~dp0backend\src\CmsEdu.Api && dotnet run"

echo [5/5] Khoi dong Frontend (Port 5173)...
start "CMS Edu - Frontend (Port 5173)" cmd /k "cd /d %~dp0frontend && npm run dev"

echo.
echo ========================================================
echo   TAT CA CAC DICH VU DA DUOC KHOI DONG THANH CONG!
echo   - Qdrant Dashboard: http://localhost:6333/dashboard
echo   - Module 2 RAG API: http://localhost:8000/docs
echo   - Module 3 AI API:  http://127.0.0.1:8001/docs
echo   - Backend Core API: http://localhost:5151/swagger
echo   - Frontend Web App: http://localhost:5173
echo ========================================================
echo.
pause
