@echo off
rem Windows blocks script files by default, this allows only this one. One line, because this file is removed while it runs.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Setup.ps1" -Uninstall & pause & exit
