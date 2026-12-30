$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force -Path "$PSScriptRoot\bin" | Out-Null
Push-Location "$PSScriptRoot\bin"
try {
if(!(Test-Path domains.txt)){
    Invoke-WebRequest -UseBasicParsing 'https://raw.githubusercontent.com/hagezi/dns-blocklists/main/wildcard/nsfw-onlydomains.txt' -OutFile domains.tmp
    if((Get-Item domains.tmp).Length -lt 100000){throw 'Incomplete domain list'}
    Move-Item domains.tmp domains.txt
}
if(!(Test-Path index.txt) -or !(Test-Path filter.pac.in) -or (Get-Item domains.txt).LastWriteTime -gt (Get-Item index.txt).LastWriteTime){
    node ..\tools\compile.cjs
    if($LASTEXITCODE){throw 'Domain compilation failed'}
}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /win32icon:..\assets\FocusGuard.ico /optimize+ /r:System.Management.dll /out:FocusGuard.exe ..\src\ui\Window.cs ..\src\windows\Filter.cs ..\src\windows\Focus.cs ..\src\core\Blacklist.cs ..\src\core\Modes.cs ..\src\core\Stats.cs ..\src\ui\BlockPage.cs ..\src\ui\Theme.cs ..\src\ui\Options.cs ..\src\core\Presets.cs /resource:..\assets\Manrope.ttf,Manrope.ttf /resource:..\licenses\Manrope-OFL.txt,Manrope-OFL.txt /resource:..\assets\blocked.html,blocked.html
if($LASTEXITCODE){throw 'Build failed'}
} finally { Pop-Location }
