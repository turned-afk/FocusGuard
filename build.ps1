$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if(!(Test-Path domains.txt)){
    Invoke-WebRequest -UseBasicParsing 'https://raw.githubusercontent.com/hagezi/dns-blocklists/main/wildcard/nsfw-onlydomains.txt' -OutFile domains.tmp
    if((Get-Item domains.tmp).Length -lt 100000){throw 'Incomplete domain list'}
    Move-Item domains.tmp domains.txt
}
if(!(Test-Path index.txt) -or !(Test-Path filter.pac.in) -or (Get-Item domains.txt).LastWriteTime -gt (Get-Item index.txt).LastWriteTime){
    node compile.cjs
    if($LASTEXITCODE){throw 'Domain compilation failed'}
}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /win32icon:FocusGuard.ico /optimize+ /r:System.Management.dll /out:FocusGuard.exe Window.cs Filter.cs Focus.cs Blacklist.cs Modes.cs
if($LASTEXITCODE){throw 'Build failed'}
