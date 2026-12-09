@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo Install .NET SDK 8 first. & pause & exit /b 1)
dotnet build Source\ResourceGizmoPanel.csproj -c Release
if errorlevel 1 (pause & exit /b 1)
if not exist ResourceGizmoPanel\Assemblies\YJ.ResourceGizmoPanel.dll (echo DLL missing & pause & exit /b 1)
powershell -NoProfile -Command "Get-ChildItem ResourceGizmoPanel/Assemblies -File | Where-Object Name -ne 'YJ.ResourceGizmoPanel.dll' | Remove-Item; Compress-Archive -Path ResourceGizmoPanel -DestinationPath ResourceGizmoPanel_v0_1_3_Mod.zip -Force"
if errorlevel 1 (pause & exit /b 1)
echo Finished: ResourceGizmoPanel_v0_1_3_Mod.zip
pause
