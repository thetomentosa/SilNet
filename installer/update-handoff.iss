var
  UpdateSucceeded: Boolean;
  HadPreviousApp: Boolean;

function OpenUpdateProcess(DesiredAccess: LongWord; InheritHandle: Boolean; ProcessId: LongWord): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForUpdateProcess(Handle: THandle; Milliseconds: LongWord): LongWord;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseUpdateHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function IsUpdateMode: Boolean;
begin
  Result := ExpandConstant('{param:SILNETUPDATE|0}') = '1';
end;
function UpdateTargetExe: String;
var TargetDir: String;
begin
  TargetDir := ExpandConstant('{param:DIR|}');
  if TargetDir = '' then TargetDir := ExpandConstant('{localappdata}\Programs\SilNet');
  Result := AddBackslash(TargetDir) + 'SilNet.exe';
end;

function InitializeSetup: Boolean;
var ParentId, I: Integer; ParentHandle: THandle;
begin
  Result := True;
  if not IsUpdateMode then Exit;
  ParentId := StrToIntDef(ExpandConstant('{param:SILNETPID|0}'), 0);
  if ParentId > 0 then
  begin
    ParentHandle := OpenUpdateProcess($00100000, False, ParentId);
    if ParentHandle <> 0 then
    begin
      try
        Result := WaitForUpdateProcess(ParentHandle, 30000) = 0;
      finally
        CloseUpdateHandle(ParentHandle);
      end;
    end;
  end;
  if Result then
  begin
    for I := 1 to 100 do
    begin
      if not CheckForMutexes('SilNet.UI') then Break;
      Sleep(100);
    end;
    Result := not CheckForMutexes('SilNet.UI');
  end;
  if not Result then
    MsgBox('SilNet kapanamadığı için güncelleme başlatılmadı. Tepsi menüsünden Çıkış seçip tekrar dene.', mbError, MB_OK);
  HadPreviousApp := FileExists(UpdateTargetExe);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssDone then UpdateSucceeded := True;
end;

procedure DeinitializeSetup;
var ResultCode: Integer; PreviousExe: String;
begin
  if IsUpdateMode and HadPreviousApp and (not UpdateSucceeded) and (not CheckForMutexes('SilNet.UI')) then
  begin
    PreviousExe := UpdateTargetExe;
    if FileExists(PreviousExe) then
      ShellExec('', PreviousExe, '--update-failed', '', SW_SHOWNORMAL, ewNoWait, ResultCode);
  end;
end;
