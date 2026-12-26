Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
SetCompressorDictSize 16
!include MUI2.nsh
!include LogicLib.nsh
!include nsDialogs.nsh
!include x64.nsh
!include Win\COM.nsh
!include models.nsh
!include ocr.nsh

!define Key "Software\Microsoft\Windows\CurrentVersion\Uninstall\SnapTranslate_7168"
!define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"
!define RunName "SnapTranslate_7168"
!define Exe "SnapTranslate.exe"
!define Name "截图翻译"
!ifdef LITE
    !define Edition "轻量版"
    !define Feature "支持 16 种语言的本地文字识别和在线翻译。Google 和火山翻译均需联网。"
    OutFile "..\SnapTranslate-Setup-Lite.exe"
!else
    !define Edition "完整版"
    !define Feature "支持 16 种语言的本地文字识别和在线翻译。另含中英互译模型，断网时也能在中文和英语之间翻译。"
    OutFile "..\SnapTranslate-Setup.exe"
!endif
Name "${Name} · ${Edition}"
Caption "安装${Name} · ${Edition}"
BrandingText "SnapTranslate   1.2.1   /   x64"
InstallDir "$LOCALAPPDATA\Programs\SnapTranslate"
VIProductVersion "1.2.1.0"
VIAddVersionKey "FileVersion" "1.2.1"
VIAddVersionKey "ProductName" "${Name}"
VIAddVersionKey "FileDescription" "${Name}安装程序 · ${Edition}"
VIAddVersionKey "LegalCopyright" "SnapTranslate"
!define MUI_ABORTWARNING
!define MUI_DIRECTORYPAGE_TEXT_TOP "${Feature}$\r$\n$\r$\n请选择当前用户可写的独立文件夹。升级时会保留原来的快捷键和翻译偏好。"
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE ValidateFolder
!insertmacro MUI_PAGE_DIRECTORY
Page custom ShowOptions ReadOptions
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\${Exe}"
!define MUI_FINISHPAGE_RUN_TEXT "启动截图翻译"
!define MUI_FINISHPAGE_TEXT "程序在系统托盘运行。按 Ctrl + Alt + Z 即可截图，实际快捷键可在托盘菜单查看或修改。$\r$\n$\r$\n需要卸载时，请在 Windows 的“已安装的应用”中选择“截图翻译”。"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Var Desk
Var MenuLink
Var Startup
Var DeskBox
Var MenuBox
Var StartupBox
Var Previous
Var OldDesk
Var OldMenu
Var LinkTarget

Function ValidateFolder
    ${If} $Previous != ""
        ${If} $Previous != $INSTDIR
            MessageBox MB_ICONSTOP "已安装的版本位于 $Previous。更换目录前，请先卸载旧版。" /SD IDOK
            Abort
        ${EndIf}
        Return
    ${EndIf}
    FindFirst $0 $1 "$INSTDIR\*.*"
    ${If} $0 != ""
        ${While} $1 != ""
            ${If} $1 != "."
            ${AndIf} $1 != ".."
                FindClose $0
                MessageBox MB_ICONEXCLAMATION "为了保护现有文件，请选择空文件夹或新的子目录。" /SD IDOK
                Abort
            ${EndIf}
            FindNext $0 $1
        ${EndWhile}
        FindClose $0
    ${EndIf}
FunctionEnd

Function .onInit
    ${IfNot} ${RunningX64}
        MessageBox MB_ICONSTOP "截图翻译需要 64 位 Windows。" /SD IDOK
        Abort
    ${EndIf}
    SetRegView 64
    SetShellVarContext current
    ReadRegStr $Previous HKCU "${Key}" "InstallLocation"
    ReadRegDWORD $OldDesk HKCU "${Key}" "Desktop"
    ReadRegDWORD $OldMenu HKCU "${Key}" "StartMenu"
    StrCpy $Desk 1
    StrCpy $MenuLink 1
    StrCpy $Startup 0
    ${If} $Previous != ""
        StrCpy $INSTDIR $Previous
        StrCpy $Desk $OldDesk
        StrCpy $MenuLink $OldMenu
        ReadRegStr $0 HKCU "${RunKey}" "${RunName}"
        ${If} $0 == '"$Previous\${Exe}"'
            StrCpy $Startup 1
        ${EndIf}
    ${ElseIf} ${Silent}
        StrCpy $Desk 0
        StrCpy $MenuLink 0
    ${EndIf}
FunctionEnd

Function ShowOptions
    ${If} $Previous == ""
        System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "Local\SnapTranslate_7168")p.r0'
        ${If} $0 P<> 0
            System::Call 'kernel32::CloseHandle(p r0)'
            MessageBox MB_ICONINFORMATION "检测到已运行的便携版。请先右键托盘图标退出旧版，以便安装完成后能启动新版。"
        ${EndIf}
    ${EndIf}
    !insertmacro MUI_HEADER_TEXT "安装选项" "为当前 Windows 账户设置快捷方式和启动行为。"
    nsDialogs::Create 1018
    Pop $0
    ${If} $0 == error
        Abort
    ${EndIf}
    ${NSD_CreateLabel} 0 4u 100% 13u "快捷方式"
    Pop $0
    ${NSD_CreateCheckbox} 8u 24u 94% 14u "在桌面创建快捷方式"
    Pop $DeskBox
    ${NSD_SetState} $DeskBox $Desk
    ${NSD_CreateCheckbox} 8u 45u 94% 14u "在开始菜单创建快捷方式"
    Pop $MenuBox
    ${NSD_SetState} $MenuBox $MenuLink
    ${NSD_CreateLabel} 0 74u 100% 13u "启动方式"
    Pop $0
    ${NSD_CreateCheckbox} 8u 94u 94% 14u "开机自启（登录 Windows 后在托盘运行）"
    Pop $StartupBox
    ${NSD_SetState} $StartupBox $Startup
    ${NSD_CreateLabel} 8u 119u 94% 24u "安装后也可右键托盘图标修改开机自启和截图快捷键。"
    Pop $0
    nsDialogs::Show
FunctionEnd
Function ReadOptions
    ${NSD_GetState} $DeskBox $Desk
    ${NSD_GetState} $MenuBox $MenuLink
    ${NSD_GetState} $StartupBox $Startup
FunctionEnd

!macro CloseInstalled
    FindWindow $0 "" "SnapTranslate.7168|$INSTDIR\${Exe}"
    ${If} $0 != 0
        SendMessage $0 0x10 0 0 /TIMEOUT=2500
        Sleep 500
    ${EndIf}
!macroend

; Only modify a shortcut if it still points at our installed executable.
!macro ReadLink Location
    StrCpy $LinkTarget ""
    !insertmacro ComHlpr_CreateInProcInstance ${CLSID_ShellLink} ${IID_IShellLink} r2 ""
    ${If} $2 P<> 0
        ${IUnknown::QueryInterface} $2 '("${IID_IPersistFile}",.r3)'
        ${If} $3 P<> 0
            ${IPersistFile::Load} $3 '("${Location}",0).r4'
            ${If} $4 = 0
                ${IShellLink::GetPath} $2 '(.r5,${NSIS_MAX_STRLEN},0,4).r4'
                ${If} $4 = 0
                    StrCpy $LinkTarget $5
                ${EndIf}
            ${EndIf}
            ${IUnknown::Release} $3 ""
        ${EndIf}
        ${IUnknown::Release} $2 ""
    ${EndIf}
!macroend

!macro RemoveLink Location
    ${If} ${FileExists} "${Location}"
        !insertmacro ReadLink "${Location}"
        ${If} $LinkTarget == "$INSTDIR\${Exe}"
            Delete "${Location}"
        ${EndIf}
    ${EndIf}
!macroend

!macro Link Flag Old Location
    ${If} $${Flag} == 1
        ${IfNot} ${FileExists} "${Location}"
            ClearErrors
            CreateShortcut "${Location}" "$INSTDIR\${Exe}"
            IfErrors linkfailed
        ${Else}
            !insertmacro ReadLink "${Location}"
            ${If} $LinkTarget != "$INSTDIR\${Exe}"
                StrCpy $${Flag} 0
                MessageBox MB_ICONINFORMATION "已有同名快捷方式，已保留原文件。$\r$\n${Location}" /SD IDOK
            ${EndIf}
        ${EndIf}
    ${ElseIf} $${Old} == 1
        !insertmacro RemoveLink "${Location}"
    ${EndIf}
!macroend

Section "截图翻译"
    SetRegView 64
    SetShellVarContext current
    Call ValidateFolder
    ${If} $Previous != ""
        !insertmacro CloseInstalled
    ${EndIf}
    SetOutPath "$INSTDIR"
    File /oname=${Exe} "..\SnapTranslate.next.exe"
    File /oname=README.md "..\docs\使用说明.md"
    !insertmacro InstallOcr
    !ifndef LITE
        !insertmacro InstallModels
        SetOutPath "$INSTDIR"
    !else
        ReadRegDWORD $0 HKCU "${Key}" "Models"
        ${If} $0 == 1
            !insertmacro RemoveModels
        ${EndIf}
    !endif
    ClearErrors
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    WriteRegStr HKCU "${Key}" "DisplayName" "${Name} (${Edition})"
    WriteRegStr HKCU "${Key}" "DisplayVersion" "1.2.1"
    WriteRegStr HKCU "${Key}" "DisplayIcon" "$INSTDIR\${Exe}"
    WriteRegStr HKCU "${Key}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${Key}" "InstallLocation" "$INSTDIR"
    WriteRegDWORD HKCU "${Key}" "NoModify" 1
    WriteRegDWORD HKCU "${Key}" "NoRepair" 1
    !ifdef LITE
        WriteRegDWORD HKCU "${Key}" "Models" 0
    !else
        WriteRegDWORD HKCU "${Key}" "Models" 1
    !endif
    SectionGetSize 0 $0
    WriteRegDWORD HKCU "${Key}" "EstimatedSize" $0
    IfErrors failed
    !insertmacro Link Desk OldDesk "$DESKTOP\截图翻译.lnk"
    WriteRegDWORD HKCU "${Key}" "Desktop" $Desk
    !insertmacro Link MenuLink OldMenu "$SMPROGRAMS\截图翻译.lnk"
    WriteRegDWORD HKCU "${Key}" "StartMenu" $MenuLink
    ReadRegStr $0 HKCU "${RunKey}" "${RunName}"
    ClearErrors
    ${If} $Startup == 1
        WriteRegStr HKCU "${RunKey}" "${RunName}" '"$INSTDIR\${Exe}"'
    ${ElseIf} $0 == '"$INSTDIR\${Exe}"'
        DeleteRegValue HKCU "${RunKey}" "${RunName}"
    ${EndIf}
    IfErrors failed
    Goto done
    linkfailed:
    MessageBox MB_ICONEXCLAMATION "快捷方式创建失败，请检查目录权限后重试。" /SD IDOK
    Abort
    failed:
    MessageBox MB_ICONSTOP "无法完成安装，请检查安装目录或当前账户的写入权限。" /SD IDOK
    Abort
    done:
SectionEnd

Section "Uninstall"
    SetRegView 64
    SetShellVarContext current
    ReadRegStr $0 HKCU "${Key}" "InstallLocation"
    ${If} $0 != $INSTDIR
        MessageBox MB_ICONSTOP "安装位置不匹配，已停止卸载。" /SD IDOK
        Abort
    ${EndIf}
    !insertmacro CloseInstalled
    ClearErrors
    Delete "$INSTDIR\${Exe}"
    IfErrors busy
    ReadRegStr $0 HKCU "${RunKey}" "${RunName}"
    ${If} $0 == '"$INSTDIR\${Exe}"'
        DeleteRegValue HKCU "${RunKey}" "${RunName}"
    ${EndIf}
    ReadRegDWORD $0 HKCU "${Key}" "Desktop"
    ${If} $0 == 1
        !insertmacro RemoveLink "$DESKTOP\截图翻译.lnk"
    ${EndIf}
    ReadRegDWORD $0 HKCU "${Key}" "StartMenu"
    ${If} $0 == 1
        !insertmacro RemoveLink "$SMPROGRAMS\截图翻译.lnk"
    ${EndIf}
    !ifndef LITE
        !insertmacro RemoveModels
    !endif
    !insertmacro RemoveOcr
    Delete "$INSTDIR\README.md"
    Delete "$INSTDIR\preferences.txt"
    Delete "$INSTDIR\shortcut.txt"
    Delete "$INSTDIR\Uninstall.exe"
    DeleteRegKey HKCU "${Key}"
    RMDir "$INSTDIR"
    Goto done
    busy:
    MessageBox MB_ICONSTOP "请退出托盘中的截图翻译后重试。" /SD IDOK
    Abort
    done:
SectionEnd
