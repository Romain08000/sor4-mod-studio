; Installeur de SOR4 Mod Studio (Inno Setup 7). Compiler : ISCC.exe /DAppVer=1.0.0 SOR4ModStudio.iss
; Installation par utilisateur : pas de droits d'administrateur, et la mise à jour intégrée peut remplacer l'exe.
#ifndef AppVer
  #define AppVer "0.0.0"
#endif
#ifndef ExeDir
  #define ExeDir "..\artifacts\publish"
#endif
#define AppName "SOR4 Mod Studio"
#define Exe "SOR4ModStudio.exe"

[Setup]
AppId={{6E0B6C1E-3A57-4C1B-9A5D-50524D4F4453}
AppName={#AppName}
AppVersion={#AppVer}
AppVerName={#AppName}
AppPublisher=Projet de fans, non officiel
AppPublisherURL=https://github.com/Romain08000/sor4-mod-studio
AppSupportURL=https://github.com/Romain08000/sor4-mod-studio/issues
VersionInfoVersion={#AppVer}
DefaultDirName={localappdata}\Programs\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputBaseFilename=SOR4ModStudio-Installation
SetupIconFile=..\src\Sor4.App\Assets\app.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName={#AppName}
WizardStyle=modern
; L'exe est déjà compressé.
Compression=lzma2/fast
SolidCompression=no
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "bureau"; Description: "Créer une icône sur le Bureau"; Check: not ExeSurLeBureau

[Files]
Source: "{#ExeDir}\{#Exe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#AppName}"; Filename: "{app}\{#Exe}"
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\{#Exe}"; Tasks: bureau

[Run]
Filename: "{app}\{#Exe}"; Description: "Ouvrir {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Ancienne version laissée par la mise à jour intégrée.
Type: files; Name: "{app}\{#Exe}.old"
Type: files; Name: "{app}\{#Exe}.part"

[Code]
const
  CleNxm = 'Software\Classes\nxm';
  CommandeNxm = 'Software\Classes\nxm\shell\open\command';
  Precedent = 'SOR4ModStudioPrecedent';

{ Le fichier seul est déjà sur le Bureau : pas de seconde icône. }
function ExeSurLeBureau: Boolean;
begin
  Result := FileExists(ExpandConstant('{userdesktop}\{#Exe}'));
end;

{ Liens Nexus Mods : rendus au logiciel précédent, seulement s'ils pointent vers cette installation. }
procedure RendreLiensNexus;
var
  Commande, Avant: String;
begin
  if not RegQueryStringValue(HKCU, CommandeNxm, '', Commande) then exit;
  if Pos(Lowercase(ExpandConstant('{app}\{#Exe}')), Lowercase(Commande)) = 0 then exit;
  if RegQueryStringValue(HKCU, CleNxm, Precedent, Avant) and (Avant <> '') then
  begin
    RegWriteStringValue(HKCU, CommandeNxm, '', Avant);
    RegDeleteValue(HKCU, CleNxm, Precedent);
  end
  else
    RegDeleteKeyIncludingSubkeys(HKCU, CleNxm);
end;

function InitializeUninstall: Boolean;
begin
  Result := UninstallSilent or (MsgBox('Le jeu garde les mods et réglages déjà appliqués.' + #13#10 +
    'Pour les retirer, répondez Non, ouvrez SOR4 Mod Studio et cliquez sur « Revenir au jeu d''origine ».' + #13#10#13#10 +
    'Vos sauvegardes, mods et personnages restent dans le dossier de données du logiciel.' + #13#10#13#10 +
    'Désinstaller maintenant ?', mbConfirmation, MB_YESNO) = IDYES);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then RendreLiensNexus;
end;
