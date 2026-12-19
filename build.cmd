@echo off
cd /d "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /out:PricePanel.exe /r:System.Web.Extensions.dll /r:System.Net.Http.dll Ticker.cs Options.cs Overlay.cs Details.cs Layout.cs Alerts.cs AlertDialog.cs AlertTests.cs
exit /b %errorlevel%
