@echo off
cd /d "%~dp0"
set "compiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%compiler%" /nologo /target:winexe /out:ReverseShot.exe ReverseShot.cs || exit /b 1
"%compiler%" /nologo /main:Tests /out:test.exe ReverseShot.cs test.cs || exit /b 1
test.exe
