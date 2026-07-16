# VSTools

Visual Studio Community 延伸工具集。這個方案 (solution) 收錄多個自製的 Visual Studio 延伸模組 (VSIX),目標是補齊 VS 內建功能體驗不足的地方。

## 專案清單

| 專案 | 說明 | 狀態 |
|---|---|---|
| [MethodJumper](MethodJumper/README.md) | `Ctrl+Alt+T` 跳出目前檔案的方法清單,鍵盤選取後 Enter 直接跳轉並自動關閉。支援 C#(Roslyn)、C/C++、Java。用來取代體驗不佳的內建 Document Outline。 | ✅ 可用 |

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
