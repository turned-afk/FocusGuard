$env:TEMP=$pwd.Path
$env:TMP=$pwd.Path
$csc='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /out:MockGame.exe Mock.cs
& $csc /nologo /target:winexe /define:TEST /win32icon:FocusGuard.ico /optimize+ /r:System.Management.dll /out:Next.exe Window.cs Filter.cs Focus.cs Blacklist.cs Modes.cs Checks.cs
if($LASTEXITCODE){throw 'compile'}
$p=Start-Process .\Next.exe -ArgumentList /verify-focus -PassThru -Wait -WindowStyle Hidden
Get-Content focus-test.txt
if($p.ExitCode -ne 0){throw "Tests failed"}
node -e "const f=new Function('isPlainHostName',require('fs').readFileSync('work-test.js','utf8')+';return FindProxyForURL')(s=>!s.includes('.'));for(const h of ['github.com','api.github.com','youtube.com','github.com.example.org'])if(f('',h).includes('39174')===['github.com','api.github.com'].includes(h))throw Error(h)"
if($LASTEXITCODE){throw "PAC test failed"}
