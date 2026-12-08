@echo off
setlocal
set "ROOT=%~dp0.."
set "FT8=%ROOT%\third_party\ft8_lib"
set "OUT=%ROOT%\libs"
if not exist "%OUT%" mkdir "%OUT%"

if not defined VCINSTALLDIR (
  call "%ProgramFiles(x86)%\Microsoft Visual Studio\2019\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul
)

cl /nologo /O2 /LD /MD /D_CRT_SECURE_NO_WARNINGS /D_USE_MATH_DEFINES ^
  /I"%FT8%" ^
  "%~dp0ft8_wrapper.c" ^
  "%FT8%\ft8\constants.c" "%FT8%\ft8\crc.c" "%FT8%\ft8\decode.c" ^
  "%FT8%\ft8\encode.c" "%FT8%\ft8\ldpc.c" "%FT8%\ft8\message.c" "%FT8%\ft8\text.c" ^
  "%FT8%\common\monitor.c" "%FT8%\fft\kiss_fft.c" "%FT8%\fft\kiss_fftr.c" ^
  /Fe:"%OUT%\ft8.dll" /link /MACHINE:X64
if errorlevel 1 exit /b %errorlevel%
echo Built %OUT%\ft8.dll
