@echo off
rem ---------------------------------------------------------------------------
rem Morvariz license console - double-click launcher.
rem
rem No secret is set or stored here. The operator token is read by the console
rem from the environment only; this file never asks for it and never saves it.
rem No PowerShell script is used, so a restrictive execution policy cannot
rem block the launcher.
rem ---------------------------------------------------------------------------
setlocal EnableExtensions
chcp 65001 >nul
title Morvariz license console
cd /d "%~dp0"

where node.exe >nul 2>nul
if errorlevel 1 (
  echo.
  echo [X] Node.js پیدا نشد.
  echo     Node.js 20 یا بالاتر نصب کن، بعد این پنجره را ببند و دوباره اجرا کن.
  echo     https://nodejs.org
  echo.
  pause
  exit /b 1
)

node.exe -e "process.exit(Math.min(Number(process.versions.node.split('.')[0]),20)===20?0:1)"
if errorlevel 1 (
  echo.
  echo [X] نسخهٔ Node.js قدیمی است:
  node.exe -v
  echo     دست‌کم Node.js 20 لازم است.
  echo.
  pause
  exit /b 1
)

for /f "delims=" %%v in ('node.exe -v') do set "NODE_VERSION=%%v"
echo [i] Node %NODE_VERSION%

if not defined APPDATA (
  echo.
  echo [X] متغیر APPDATA تنظیم نشده است.
  echo     کنسول کلید خصوصی را فقط بیرون از مخزن و در %%APPDATA%% نگه می‌دارد.
  echo.
  pause
  exit /b 1
)
echo [i] پوشهٔ کلید: %APPDATA%\Morvariz\license-console

if not defined MORVARIZ_CONSOLE_PORT set "MORVARIZ_CONSOLE_PORT=7788"

if not defined MORVARIZ_OPERATOR_TOKEN (
  echo.
  echo [!] MORVARIZ_OPERATOR_TOKEN تنظیم نشده است.
  echo     کنسول بالا می‌آید، ولی هیچ درخواستی به API نمی‌فرستد.
  echo     در همین پنجره این را بزن و دوباره اجرا کن:
  echo         set "MORVARIZ_OPERATOR_TOKEN=توکن-اپراتور"
  echo     توکن را در فایل یا مخزن ذخیره نکن.
  echo.
)

if defined MORVARIZ_API_URL (
  echo [i] آدرس API: %MORVARIZ_API_URL%
) else (
  echo [i] آدرس API: http://127.0.0.1:5199/api/v1 (پیش‌فرض)
)

echo.
node.exe "%~dp0console.mjs" --port=%MORVARIZ_CONSOLE_PORT% --open
set "CODE=%ERRORLEVEL%"

echo.
if not "%CODE%"=="0" (
  echo [X] کنسول با کد %CODE% بسته شد. پیام‌های بالا را بخوان.
) else (
  echo [i] کنسول بسته شد.
)
pause
exit /b %CODE%
