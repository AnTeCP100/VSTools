# MethodJumper

輕量 VSIX 延伸模組:按 `Ctrl+Alt+T` 跳出目前檔案的方法清單,鍵盤選取後 Enter 直接跳轉並自動關閉。用來取代體驗不佳的內建 Document Outline(直接沿用它的快捷鍵)。

## 使用方式

| 快捷鍵 | 清單內容 |
|---|---|
| `Ctrl+Alt+T` | 方法(Method / Constructor / Function) |
| `Ctrl+Shift+Alt+T` | 屬性與型別(Property / Class / Struct / Interface / Enum) |

1. 在程式碼檔案中按快捷鍵(或 `Tools > Jump to Method` / `Jump to Property/Type`)
2. 直接輸入文字即可篩選成員名稱(不分大小寫),清單依字母排序
3. `↑` / `↓` 選取,`Enter` 跳轉並關閉,`Esc` 或點擊視窗外取消(失焦自動關閉)

## 支援語言

| 語言 | 副檔名 | 解析方式 |
|---|---|---|
| C# | `.cs` | Roslyn(Method、Constructor、Property) |
| C / C++ | `.c` `.h` `.cpp` `.hpp` `.cc` `.hh` `.cxx` `.hxx` `.inl` | 啟發式解析(函式、class/struct/enum) |
| Java | `.java` | 啟發式解析(方法、class/interface/enum) |

其他副檔名會在狀態列顯示不支援。Python / JS 預計在 VS Code 版本再加入。

啟發式解析器(`CStyleParser.cs`)的已知限制:C++ operator 多載、K&R 舊式 C 函式定義不會被列出。

## 建置

1. VS Installer 勾選「Visual Studio extension development」工作負載
2. 開啟 `VSTools.sln`,還原 NuGet 套件(需要 `Microsoft.CodeAnalysis.CSharp`)
3. `F5` 啟動實驗執行個體 (Experimental Instance) 測試
4. Release 建置後於 `bin/Release` 取得 `MethodJumper.vsix`,雙擊安裝到正式 VS

## 檔案結構

| 檔案 | 用途 |
|---|---|
| `MethodJumperPackage.cs` | AsyncPackage 進入點,註冊 Command |
| `MethodJumperCommand.cs` | 觸發邏輯:讀取文件 → Roslyn 解析 → Popup → 跳轉 |
| `MethodInfo.cs` | 資料模型(名稱、種類、行號、所屬類別) |
| `MethodListWindow.xaml(.cs)` | WPF Popup,含鍵盤導覽與自動關閉 |
| `MethodJumperPackage.vsct` | Command 定義與 `Ctrl+Alt+T` 綁定 |

## 注意事項

- `Ctrl+Alt+T` 原本是 VS 內建「文件大綱 (Document Outline)」的快捷鍵,安裝後會被本命令取代;想調整或還原,到 `Tools > Options > Environment > Keyboard` 搜尋 `Tools.JumpToMethod` 重新綁定。
- Roslyn 套件用 `ExcludeAssets="runtime"` 引用,執行時使用 VS 內建的 Roslyn,不會增加 VSIX 體積;需 VS 17.4 以上。
- 三個 GUID/ID 必須保持一致:`MethodJumperPackage.PackageGuidString` ↔ `.vsct` 的 `guidMethodJumperPackage`;`MethodJumperCommand.CommandSet` + `CommandId` ↔ `.vsct` 的 `guidMethodJumperCmdSet` + `MethodJumperCommandId`。
