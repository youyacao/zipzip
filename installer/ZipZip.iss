; 优雅草 ZipZip v1.0.4 安装脚本
; 开发商：成都市一颗优雅草科技有限公司

#define AppVersion "1.0.4"
#define PublishDir "..\artifacts\publish\win-x64"

[Setup]
AppId={{7C4E9A21-5B18-4F63-9D2E-8A6C1F04B7D3}
AppName=优雅草 ZipZip
AppVersion={#AppVersion}
AppVerName=优雅草 ZipZip v{#AppVersion}
AppPublisher=成都市一颗优雅草科技有限公司
AppPublisherURL=https://www.youyacao.com
AppSupportURL=https://www.youyacao.com
AppUpdatesURL=https://www.youyacao.cn
AppCopyright=Copyright © 2026 成都市一颗优雅草科技有限公司
VersionInfoCompany=成都市一颗优雅草科技有限公司
VersionInfoDescription=优雅草 ZipZip v{#AppVersion} 安装程序
VersionInfoProductName=优雅草 ZipZip
VersionInfoProductVersion={#AppVersion}.0
VersionInfoVersion={#AppVersion}.0
DefaultDirName={autopf}\优雅草 ZipZip
DefaultGroupName=优雅草 ZipZip
AllowNoIcons=yes
OutputDir=..\artifacts\installer
OutputBaseFilename=优雅草ZipZip-v1.0.4-安装程序
SetupIconFile=..\src\ZipZip.App\Assets\icons\logo.ico
UninstallDisplayIcon={app}\ZipZip.exe
UninstallDisplayName=优雅草 ZipZip
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableWelcomePage=no
DisableProgramGroupPage=no
LicenseFile=用户协议.txt
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
MinVersion=10.0

[Languages]
Name: "chinesesimp"; MessagesFile: "ChineseSimplified.isl"

[Messages]
WelcomeLabel1=欢迎安装优雅草 ZipZip
WelcomeLabel2=本产品由成都市一颗优雅草科技有限公司开发。%n%n公司官网：www.youyacao.com%n优雅草软件大全官网：www.youyacao.cn%n%n即将安装优雅草 ZipZip v{#AppVersion}。继续前请阅读并同意《用户协议》和《隐私政策》。
FinishedLabel=优雅草 ZipZip 已安装完成。文件关联已按您刚才的勾选写入。%n%n开发商：成都市一颗优雅草科技有限公司%n公司官网：www.youyacao.com%n优雅草软件大全官网：www.youyacao.cn

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "隐私政策.txt"; Flags: dontcopy

[Icons]
Name: "{group}\优雅草 ZipZip"; Filename: "{app}\ZipZip.exe"
Name: "{group}\卸载 优雅草 ZipZip"; Filename: "{uninstallexe}"
Name: "{autodesktop}\优雅草 ZipZip"; Filename: "{app}\ZipZip.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ZipZip.exe"; Description: "启动优雅草 ZipZip"; Flags: nowait postinstall skipifsilent

[Code]
var
  PrivacyPage: TWizardPage;
  PrivacyMemo: TNewMemo;
  PrivacyCheck: TNewCheckBox;
  AssocPage: TWizardPage;
  AssocBoxes: array[0..10] of TNewCheckBox;

function LoadUnicodeFile(const FileName: string): string;
var
  Lines: TStringList;
begin
  Lines := TStringList.Create;
  try
    Lines.LoadFromFile(FileName);
    Result := Lines.Text;
  finally
    Lines.Free;
  end;
end;

procedure PrivacyCheckClick(Sender: TObject);
begin
  WizardForm.NextButton.Enabled := PrivacyCheck.Checked;
end;

procedure InitializeAssociationPage; forward;

procedure InitializeWizard;
var
  PrivacyFile: string;
begin
  ExtractTemporaryFile('隐私政策.txt');
  PrivacyFile := ExpandConstant('{tmp}\隐私政策.txt');

  PrivacyPage := CreateCustomPage(wpLicense, '隐私政策', '请阅读《隐私政策》。同意后才能继续安装。');

  PrivacyMemo := TNewMemo.Create(PrivacyPage);
  PrivacyMemo.Parent := PrivacyPage.Surface;
  PrivacyMemo.ReadOnly := True;
  PrivacyMemo.ScrollBars := ssVertical;
  PrivacyMemo.Font.Name := 'Microsoft YaHei UI';
  PrivacyMemo.Font.Size := 9;
  PrivacyMemo.Left := 0;
  PrivacyMemo.Top := 0;
  PrivacyMemo.Width := PrivacyPage.SurfaceWidth;
  PrivacyMemo.Height := PrivacyPage.SurfaceHeight - ScaleY(28);
  PrivacyMemo.Text := LoadUnicodeFile(PrivacyFile);

  PrivacyCheck := TNewCheckBox.Create(PrivacyPage);
  PrivacyCheck.Parent := PrivacyPage.Surface;
  PrivacyCheck.Caption := '我已阅读并同意《隐私政策》';
  PrivacyCheck.Left := 0;
  PrivacyCheck.Top := PrivacyPage.SurfaceHeight - ScaleY(22);
  PrivacyCheck.Width := PrivacyPage.SurfaceWidth;
  PrivacyCheck.OnClick := @PrivacyCheckClick;
  InitializeAssociationPage;
end;

function AssocExt(Index: Integer): string;
begin
  case Index of
    0: Result := '.zip';
    1: Result := '.rar';
    2: Result := '.7z';
    3: Result := '.tar';
    4: Result := '.gz';
    5: Result := '.bz2';
    6: Result := '.xz';
    7: Result := '.tgz';
    8: Result := '.tbz';
    9: Result := '.tbz2';
    10: Result := '.txz';
  else
    Result := '';
  end;
end;

function AssocName(Index: Integer): string;
begin
  case Index of
    0: Result := 'ZIP（.zip）';
    1: Result := 'RAR（.rar）';
    2: Result := '7z（.7z）';
    3: Result := 'TAR（.tar）';
    4: Result := 'GZ（.gz）';
    5: Result := 'BZ2（.bz2）';
    6: Result := 'XZ（.xz）';
    7: Result := 'TGZ（.tgz）';
    8: Result := 'TBZ（.tbz）';
    9: Result := 'TBZ2（.tbz2）';
    10: Result := 'TXZ（.txz）';
  else
    Result := '';
  end;
end;

function AssocArguments: string;
var
  Index: Integer;
begin
  Result := '--associate';
  for Index := 0 to 10 do
    if AssocBoxes[Index].Checked then
      Result := Result + ' ' + AssocExt(Index);
end;

procedure InitializeAssociationPage;
var
  Index, Column, Row, ItemWidth: Integer;
begin
  AssocPage := CreateCustomPage(wpInstalling, '关联压缩格式', '安装已经完成。请选择双击时用优雅草 ZipZip 打开的格式。默认全部勾选，取消勾选则不关联该格式。');
  ItemWidth := (AssocPage.SurfaceWidth - ScaleX(16)) div 2;
  for Index := 0 to 10 do
  begin
    Column := Index mod 2;
    Row := Index div 2;
    AssocBoxes[Index] := TNewCheckBox.Create(AssocPage);
    AssocBoxes[Index].Parent := AssocPage.Surface;
    AssocBoxes[Index].Caption := AssocName(Index);
    AssocBoxes[Index].Checked := True;
    AssocBoxes[Index].Left := Column * (ItemWidth + ScaleX(16));
    AssocBoxes[Index].Top := ScaleY(4) + Row * ScaleY(26);
    AssocBoxes[Index].Width := ItemWidth;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = PrivacyPage.ID then
    WizardForm.NextButton.Enabled := PrivacyCheck.Checked
  else if CurPageID = AssocPage.ID then
    WizardForm.BackButton.Enabled := False;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  ResultCode: Integer;
begin
  Result := True;
  if CurPageID = PrivacyPage.ID then
  begin
    if not PrivacyCheck.Checked then
    begin
      MsgBox('请先阅读并勾选“我已阅读并同意《隐私政策》”。', mbInformation, MB_OK);
      Result := False;
    end;
  end
  else if CurPageID = AssocPage.ID then
  begin
    if not Exec(ExpandConstant('{app}\ZipZip.exe'), AssocArguments, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
      MsgBox('文件关联没有写成功。安装完成后，可以在 ZipZip 的“设置”里再选。', mbInformation, MB_OK);
  end;
end;
