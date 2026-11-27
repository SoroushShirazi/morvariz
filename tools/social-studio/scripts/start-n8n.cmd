@echo off
rem ===========================================================================
rem  Morvariz Social Studio - n8n launcher
rem
rem  Why a .cmd and not .ps1: the owner's PowerShell has a restrictive
rem  ExecutionPolicy, so .ps1 files are blocked. This file runs under cmd.exe
rem  and calls node.exe directly.
rem
rem  Why this file is ASCII only: cmd.exe cannot reliably echo non-ASCII text
rem  from a batch file (it depends on the console code page and font). All
rem  Persian messages are printed by node instead - see scripts\launch.mjs.
rem ===========================================================================
chcp 65001 >nul 2>nul
setlocal EnableExtensions
title Morvariz Social Studio - n8n

set "HERE=%~dp0"
set "STUDIO=%~dp0.."
for %%I in ("%STUDIO%") do set "STUDIO=%%~fI"
set "ROOT=%STUDIO%\..\.."
for %%I in ("%ROOT%") do set "ROOT=%%~fI"

set "N8N_RUNTIME=%ROOT%\tools\n8n\runtime"
set "N8N_BIN=%N8N_RUNTIME%\node_modules\n8n\bin\n8n"
set "DATA=%STUDIO%\runtime\n8n"
set "PORT=5678"
set "EDITOR_URL=http://127.0.0.1:%PORT%/"

rem ---- required environment for n8n -----------------------------------------
rem No secrets here. These only keep a local, quiet single-user instance.
set "N8N_USER_FOLDER=%DATA%"
set "N8N_PORT=%PORT%"
set "N8N_HOST=127.0.0.1"
set "N8N_PROTOCOL=http"
set "N8N_SECURE_COOKIE=false"
set "N8N_DIAGNOSTICS_ENABLED=false"
set "N8N_VERSION_NOTIFICATIONS_ENABLED=false"
set "N8N_PERSONALIZATION_ENABLED=false"
set "N8N_TEMPLATES_ENABLED=false"
set "N8N_HIRING_BANNER_ENABLED=false"
set "N8N_LOG_LEVEL=info"
set "GENERIC_TIMEZONE=Asia/Tehran"
set "TZ=Asia/Tehran"
set "NODEJS_PREFER_IPV4=true"
set "SOCIAL_STUDIO_HOME=%STUDIO%"

rem ---- node must exist before anything else --------------------------------
where node >nul 2>nul
if errorlevel 1 goto :no_node

rem ---- data folder ---------------------------------------------------------
if not exist "%DATA%" mkdir "%DATA%" >nul 2>nul

rem ---- banner + pre-launch checks (Persian output comes from node) --------
node "%HERE%launch.mjs" banner
if errorlevel 1 goto :stop

rem ---- open the browser only when n8n is really answering ----------------
start "" /b node "%HERE%open-when-ready.mjs" "%EDITOR_URL%" 600

rem ---- run n8n in this same window (Ctrl+C works natively here) ----------
pushd "%N8N_RUNTIME%"
node "%N8N_BIN%" start
set "N8N_EXIT=%ERRORLEVEL%"
popd

node "%HERE%launch.mjs" failed %N8N_EXIT%
echo.
pause
exit /b %N8N_EXIT%

:no_node
echo.
echo   [X] node.exe was not found on PATH.
echo.
echo   Install Node.js 24 LTS from nodejs.org, then close and reopen this window.
echo   Persian guide: tools\social-studio\scripts\README-FA.md
echo.
pause
exit /b 1

:stop
echo.
pause
exit /b 1
