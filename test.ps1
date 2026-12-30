$env:TEMP=$pwd.Path
$env:TMP=$pwd.Path
$csc='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /out:MockGame.exe Mock.cs
& $csc /nologo /target:winexe /define:TEST /win32icon:FocusGuard.ico /optimize+ /r:System.Management.dll /out:Next.exe Window.cs Filter.cs Focus.cs Blacklist.cs Checks.cs
if($LASTEXITCODE){throw 'compile'}
$p=Start-Process .\Next.exe -ArgumentList /verify-focus -PassThru -Wait -WindowStyle Hidden
Get-Content focus-test.txt


