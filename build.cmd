@echo off
rem Baut SpeechMike.exe mit dem C#-Compiler, den Windows mitbringt (.NET Framework 4.8).
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 ^
  /win32manifest:app.manifest /out:SpeechMike.exe ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /r:System.Management.dll /r:System.Web.Extensions.dll ^
  src\*.cs
exit /b %ERRORLEVEL%
