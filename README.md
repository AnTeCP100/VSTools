# VSTools

Visual Studio Community 延伸工具集。這個方案 (solution) 收錄多個自製的 Visual Studio 延伸模組 (VSIX),目標是補齊 VS 內建功能體驗不足的地方。

## 專案清單

| 專案 | 說明 | 狀態 |
|---|---|---|
| [MethodJumper](MethodJumper/README.md) | 鍵盤優先的導覽彈窗:`Ctrl+Alt+T` 方法清單、`Ctrl+Shift+Alt+T` 屬性/型別、`Ctrl+Alt+E` 錯誤清單(錯誤/警告,可切此檔案或整個方案)。輸入即篩選,Enter 跳轉,點外面即關,彈窗間可直接切換;附自訂工具列。支援 C#(Roslyn)、C/C++、Java。 | ✅ 可用 (v2.1) |

之後會陸續加入其他工具專案。

## 開發環境

- Visual Studio 2022(17.4 以上)
- Visual Studio Installer 勾選「**Visual Studio extension development**」工作負載

## 建置與測試

1. 開啟 `VSTools.sln`,還原 NuGet 套件
2. 將要測試的專案設為啟始專案,按 `F5` 啟動實驗執行個體 (Experimental Instance)
3. Release 建置後,各專案的 `bin/Release/*.vsix` 即為安裝檔,雙擊可安裝至正式 VS

## 授權

[MIT License](LICENSE)
