@echo off
set G=C:\Program Files\Gstarsoft\GstarCAD2019
set F=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
cd /d "%~dp0"
"%F%\csc.exe" /nologo /target:library /platform:x64 /codepage:65001 /out:KesifPanel4.dll /resource:Panel.xaml,Panel.xaml ^
 /r:"%G%\gmap.dll" /r:"%G%\gmdb.dll" /r:"%F%\WPF\PresentationFramework.dll" /r:"%F%\WPF\PresentationCore.dll" /r:"%F%\WPF\WindowsBase.dll" ^
 /r:"%F%\WPF\WindowsFormsIntegration.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll /r:System.Core.dll ^
 Motor.cs Excel.cs Panel.cs Cad.cs
