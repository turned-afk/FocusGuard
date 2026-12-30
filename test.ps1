$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\bin"
try {
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$env:TEMP=$pwd.Path
$env:TMP=$pwd.Path
$csc='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /out:MockGame.exe ..\tests\Mock.cs
if($LASTEXITCODE){throw "Mock build failed"}
& $csc /nologo /target:winexe /define:TEST /win32icon:..\assets\FocusGuard.ico /optimize+ /r:System.Management.dll /out:Next.exe ..\src\ui\Window.cs ..\src\windows\Filter.cs ..\src\windows\Focus.cs ..\src\core\Blacklist.cs ..\src\core\Modes.cs ..\src\core\Stats.cs ..\src\ui\BlockPage.cs ..\src\ui\Theme.cs ..\src\ui\Options.cs ..\src\core\Presets.cs /resource:..\assets\Manrope.ttf,Manrope.ttf /resource:..\licenses\Manrope-OFL.txt,Manrope-OFL.txt /resource:..\assets\blocked.html,blocked.html ..\tests\Checks.cs
if($LASTEXITCODE){throw 'compile'}
$p=Start-Process .\Next.exe -ArgumentList /verify-focus -PassThru -Wait -WindowStyle Hidden
node ..\tests\page.cjs
if($LASTEXITCODE){throw 'HTML test failed'}
Get-Content focus-test.txt
if($p.ExitCode -ne 0 -or (Get-Content focus-test.txt -Raw).Trim() -ne "PASS"){throw "Tests failed"}
node -e "const f=new Function('isPlainHostName',require('fs').readFileSync('work-test.js','utf8')+';return FindProxyForURL')(s=>!s.includes('.'));for(const h of ['github.com','api.github.com','youtube.com','github.com.example.org'])if(f('',h).includes('39174')===['github.com','api.github.com'].includes(h))throw Error(h)"
if($LASTEXITCODE){throw "PAC test failed"}

node -e "const f=new Function('isPlainHostName',require('fs').readFileSync('custom-test.js','utf8')+';return FindProxyForURL')(s=>!s.includes('.'));for(const h of ['sub.example.org','example.org','probe.focusguard.invalid','example.org.test'])if(f('',h).includes('39174')!==h.endsWith('example.org'))throw Error(h)"
if($LASTEXITCODE){throw "Custom PAC test failed"}
} finally { $env:TEMP=$oldTemp; $env:TMP=$oldTmp; Pop-Location }
