#define Version "1.5.0"
[Setup]
AppId=FocusGuard.Windows
AppName=FocusGuard
AppVersion={#Version}
AppPublisher=turned-afk
AppPublisherURL=https://github.com/turned-afk/FocusGuard
AppSupportURL=https://github.com/turned-afk/FocusGuard/issues
AppUpdatesURL=https://github.com/turned-afk/FocusGuard/releases
DefaultDirName={localappdata}\Programs\FocusGuard
DefaultGroupName=FocusGuard
DisableProgramGroupPage=yes
DisableDirPage=no
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=..\assets\FocusGuard.ico
UninstallDisplayIcon={app}\FocusGuard.exe
WizardStyle=modern dark windows11
WizardSizePercent=110
OutputDir=..\bin
OutputBaseFilename=FocusGuard-v{#Version}-Setup
Compression=lzma2
SolidCompression=yes
CloseApplications=no
RestartApplications=no
AppMutex=Local\FocusGuard.Installed
UsePreviousAppDir=yes
AllowNoIcons=yes
VersionInfoVersion={#Version}.0

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
ru.WelcomeLabel1=FocusGuard {#Version}
ru.WelcomeLabel2=Блокировка сайтов и приложений для Windows.%n%nПрограмма установится для твоей учётной записи. Права администратора не нужны.%n%nЕсли ты обновляешь FocusGuard, выбери прежнюю папку. Твои пресеты, записка и статистика сохранятся.
ru.FinishedLabel=FocusGuard установлен. Начни с «Настройки → Блокировки → Проверить правила». Там можно проверить сайт или приложение без запуска сессии.

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; Flags: unchecked

[Files]
Source: "..\bin\FocusGuard.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\domains.txt"; DestDir: "{app}\data"; Flags: ignoreversion
Source: "..\bin\index.txt"; DestDir: "{app}\data"; Flags: ignoreversion
Source: "..\bin\filter.pac.in"; DestDir: "{app}\data"; Flags: ignoreversion
Source: "..\licenses\LICENSE-HaGeZi.txt"; DestDir: "{app}\data"; Flags: ignoreversion
Source: "..\licenses\Manrope-OFL.txt"; DestDir: "{app}\data"; Flags: ignoreversion

[INI]
Filename: "{app}\installed.ini"; Section: "Setup"; Key: "Version"; String: "{#Version}"

[UninstallDelete]
Type: files; Name: "{app}\installed.ini"

[Icons]
Name: "{group}\FocusGuard"; Filename: "{app}\FocusGuard.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\FocusGuard"; Filename: "{app}\FocusGuard.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\FocusGuard.exe"; Description: "Открыть FocusGuard"; Flags: nowait postinstall skipifsilent

[Code]
const
  SessionMessage = 'Сначала дождись завершения активных режимов и выйди из FocusGuard через трей. Если программа закрылась неожиданно, запусти её снова для восстановления таймеров.';

function HasSession: Boolean;
var
  Dir: String;
begin
  Dir := ExpandConstant('{app}\data\');
  Result := FileExists(Dir + 'deadline.utc') or FileExists(Dir + 'focus.utc') or
            FileExists(Dir + 'reset.utc') or FileExists(Dir + 'custom.utc');
end;

function InitializeSetup: Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    SuppressibleMsgBox('Для работы нужен .NET Framework 4.8 или новее.', mbError, MB_OK, IDOK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if HasSession then Result := SessionMessage;
end;

function InitializeUninstall: Boolean;
begin
  Result := not HasSession;
  if not Result then SuppressibleMsgBox(SessionMessage, mbError, MB_OK, IDOK);
end;

function InternetSetOption(h: LongWord; opt: LongWord; buf: LongWord; len: LongWord): Boolean;
  external 'InternetSetOptionW@wininet.dll stdcall';

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  RunKey, NetKey, Command, Url, Base: String;
begin
  if Step <> usUninstall then exit;
  RunKey := 'Software\Microsoft\Windows\CurrentVersion\Run';
  NetKey := 'Software\Microsoft\Windows\CurrentVersion\Internet Settings';
  { Only clean an abandoned route owned by this exact installation. }
  if not RegQueryStringValue(HKCU, RunKey, 'FocusGuard', Command) then exit;
  if CompareText(Command, '"' + ExpandConstant('{app}\FocusGuard.exe') + '" /background') <> 0 then exit;
  if RegQueryStringValue(HKCU, NetKey, 'AutoConfigURL', Url) then begin
    Base := Copy(Url, 1, Pos('?', Url + '?') - 1);
    if (Base = 'http://127.0.0.1:39173/guard.pac') or (Base = 'http://127.0.0.1:39173/work.pac') then begin
      RegDeleteValue(HKCU, NetKey, 'AutoConfigURL');
      InternetSetOption(0, 39, 0, 0);
      InternetSetOption(0, 37, 0, 0);
    end;
  end;
  RegDeleteValue(HKCU, RunKey, 'FocusGuard');
end;
