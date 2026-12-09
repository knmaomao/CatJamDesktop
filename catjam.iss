; ============================================================
;  Instalador do Cat Jam Desktop (Inno Setup 6.3 ou mais novo)
;
;  Como usar:
;   1. Rode o publicar-catjam.bat (gera a pasta "publish").
;   2. Abra este arquivo no Inno Setup e clique em Build > Compile
;      (ou aperte Ctrl+F9).
;   3. O instalador aparece em: instalador\CatJamDesktop-Setup.exe
;
;  Este arquivo deve ficar na pasta CatJamDesktop, ao lado da
;  pasta "publish".
; ============================================================

#define MyAppName "Cat Jam Desktop"
#define MyAppVersion "1.0.0"
#define MyAppExeName "CatJamDesktop.exe"

[Setup]
AppId={{9C7446BE-1717-4C05-9667-7B14C346B27A}
AppName={#MyAppName}
AppVersion={#MyAppVersion}

; Pasta de instalacao: C:\Program Files\Cat Jam Desktop
; (o programa e 64 bits; para instalar em "Program Files (x86)"
;  troque {autopf} por {autopf32})
DefaultDirName={autopf}\{#MyAppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

; Instalar em Program Files exige permissao de administrador.
PrivilegesRequired=admin

UninstallDisplayIcon={app}\{#MyAppExeName}
OutputDir=instalador
OutputBaseFilename=CatJamDesktop-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
; Caixa marcada por padrao: criar atalho na area de trabalho.
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; Copia tudo o que o publicar-catjam.bat gerou (o .exe e a pasta Assets).
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; O gato nao tem janela nem icone na barra de tarefas; garante que ele
; seja fechado antes de remover os arquivos.
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im {#MyAppExeName}"; Flags: runhidden; RunOnceId: "EncerrarCatJam"
