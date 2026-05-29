# CSharpier + EditorConfig 程式碼格式化教學指南

本文件說明如何在此專案中以 **CSharpier** 作為 `.cs` 檔的格式化工具，並搭配 **`.editorconfig`** 管理程式碼風格規則。內容涵蓋安裝、設定、VS Code 整合與背後的設計取捨。

---

## 核心觀念：職責分離

最重要的一個原則 —— **「排版」與「程式碼風格」由不同工具負責，互不重疊**：

| 工具 | 負責範圍 | 例子 |
| --- | --- | --- |
| **CSharpier** | 排版（whitespace） | 縮排、換行、空白、自動斷行、括號位置 |
| **`.editorconfig`（Roslyn analyzer）** | 程式碼風格 / 命名 / 語言規則 | `var` 偏好、`using` 排序、命名規範、expression-bodied |

> **為什麼要分離？**
> .NET 內建的整體格式化規則 `IDE0055` 與 CSharpier 的排版邏輯會互相衝突。若兩者同時生效，存檔時可能反覆改寫同一段程式碼。因此我們**在 `.editorconfig` 停用 `IDE0055`，把排版權完全交給 CSharpier**。
> 參考：[CSharpier — Integrating With Linters](https://csharpier.com/docs/IntegratingWithLinters)

---

## 專案結構概覽

```ascii
MyApp02.sln
├── .config/
│   └── dotnet-tools.json        ← 本機工具 manifest（csharpier、dotnet-ef）
├── .editorconfig                ← 程式碼風格 / 命名規則 + 停用 IDE0055
├── .vscode/
│   ├── settings.json            ← 設 CSharpier 為預設格式化器、存檔自動格式化
│   ├── extensions.json          ← 推薦安裝 CSharpier 擴充
│   └── tasks.json               ← format / format:check / format:style 工作
├── .devcontainer/
│   └── devcontainer.json        ← postCreateCommand 還原本機工具、安裝擴充
├── src/
│   ├── MyApp.Api/
│   ├── MyApp.Application/
│   ├── MyApp.Domain/
│   └── MyApp.Infrastructure/
└── tests/
    └── MyApp.Api.Tests/
```

**格式化工具**：CSharpier（透過 dotnet 本機工具安裝，版本鎖定於 `.config/dotnet-tools.json`）

---

## 前置需求

### 1. 安裝 CSharpier（本機工具）

本專案採用 **dotnet 本機工具（local tool）** 而非全域工具，好處是**全團隊鎖定同一版本**，避免不同版本格式化結果不一致。

manifest（`.config/dotnet-tools.json`）已存在，安裝指令會自動將 CSharpier 寫入：

```bash
dotnet tool install csharpier
```

> **說明**：若你是剛 clone 專案 / 新建 devcontainer，manifest 內已記錄 CSharpier，只需執行還原即可（不必重新 install）：
>
> ```bash
> dotnet tool restore
> ```

確認安裝成功：

```bash
dotnet csharpier --version
```

### 2. （VS Code）安裝 CSharpier 擴充

工作區開啟時，VS Code 會依 `.vscode/extensions.json` 建議安裝 `csharpier.csharpier-vscode`。安裝後存檔即會自動格式化。

> **注意**：CSharpier 1.x 的 CLI 改用子指令。格式化用 `dotnet csharpier format .`、檢查用 `dotnet csharpier check .`。舊版 `dotnet csharpier .` / `--check .` 的寫法已淘汰，網路上不少舊教學仍是舊語法。

---

## 設定檔說明

### `.config/dotnet-tools.json`

```jsonc
{
  "version": 1,
  "isRoot": true,
  "tools": {
    "dotnet-ef": { "version": "8.0.27", "commands": ["dotnet-ef"], "rollForward": false },
    "csharpier": { "version": "1.2.6", "commands": ["csharpier"] }
  }
}
```

### `.editorconfig`

關鍵段落（完整內容見 repo 根目錄）：

```ini
root = true

# 跨平台一致的基本 whitespace（CSharpier 也會讀 end_of_line / indent_size / max_line_length）
[*]
indent_style = space
charset = utf-8
end_of_line = lf
insert_final_newline = true
trim_trailing_whitespace = true

[*.cs]
indent_size = 4
tab_width = 4
max_line_length = 100        # 對齊 CSharpier 的 printWidth（預設 100）

# 排版交給 CSharpier，停用整體格式化規則避免衝突
dotnet_diagnostic.IDE0055.severity = none
```

> **說明**：
> - CSharpier 會讀取 `.editorconfig` 的 `indent_style`、`indent_size`、`max_line_length`(= printWidth)、`end_of_line`，所以這些值要與 CSharpier 預期一致。
> - 若同目錄存在 `.csharpierrc`，它的優先序高於 `.editorconfig`。本專案**不建** `.csharpierrc`，統一以 `.editorconfig` 作為單一設定來源。
> - `.editorconfig` 其餘區段保留 .NET 官方範本的「語言規則 / 命名規範」，由 Roslyn analyzer 在 IDE 與建置時提示。
> - 不要在 `.editorconfig` 重新加入 `csharp_new_line_*` / `csharp_space_*` / `csharp_indent_*` 等排版規則，否則會與 CSharpier 打架。

### `.vscode/settings.json`

```jsonc
{
  "[csharp]": {
    "editor.defaultFormatter": "csharpier.csharpier-vscode",
    "editor.formatOnSave": true
  },
  "editor.formatOnSave": true
}
```

> **注意**：C# Dev Kit 自帶格式化器，會與 CSharpier 競爭。務必用 `"[csharp]"` 明確指定 `defaultFormatter` 為 CSharpier，否則存檔格式化結果可能不是 CSharpier 的。

### `.devcontainer/devcontainer.json`

container 建立時需自動還原本機工具，否則 `dotnet csharpier` 會找不到：

```jsonc
"postCreateCommand": "sudo chown -R vscode:vscode /home/vscode/.nuget && dotnet tool restore && npm install -g @anthropic-ai/claude-code"
```

擴充清單也加入 `csharpier.csharpier-vscode`。

---

## 日常使用

### VS Code（推薦）

直接**存檔**即自動以 CSharpier 格式化當前檔案，無需額外動作。

### 命令列 / VS Code Tasks

`.vscode/tasks.json` 提供三個工作（`Ctrl/Cmd+Shift+P` → `Run Task`）：

| Task | 指令 | 用途 |
| --- | --- | --- |
| `format` | `dotnet csharpier format .` | 格式化整個 repo |
| `format:check` | `dotnet csharpier check .` | 只檢查、不改檔；有未格式化檔案時 exit 1 |
| `format:style` | `dotnet format style MyApp02.sln` | analyzer 風格修正（跳過 whitespace，避免與 CSharpier 衝突） |

對應的命令列：

```bash
# 格式化整個 repo
dotnet csharpier format .

# 只檢查格式（不改檔）
dotnet csharpier check .

# 只跑 analyzer 風格修正，不碰排版
dotnet format style MyApp02.sln
```

> **提醒**：要跑 .NET 內建的 `dotnet format` 時，請只用 `style` 或 `analyzers` 子指令，**不要用裸的 `dotnet format`**（它含 whitespace 格式化，會與 CSharpier 衝突）。

---

## 典型工作流程

```ascii
1. 撰寫 / 修改 .cs 程式碼
        ↓
2. 存檔（VS Code 自動套用 CSharpier）
   或手動 dotnet csharpier format .
        ↓
3. （選用）dotnet csharpier check .  確認全部已格式化
        ↓
4. （選用）dotnet format style ...   套用 analyzer 風格建議
        ↓
5. commit
```

---

## 驗證設定是否生效

```bash
# 1. 工具可用
dotnet tool restore
dotnet csharpier --version          # → 1.2.6

# 2. 未格式化時 check 應回傳非 0
dotnet csharpier check .            # exit 1（並列出未格式化檔案）

# 3. 格式化後 check 應回傳 0
dotnet csharpier format .
dotnet csharpier check .            # exit 0
```

在 VS Code 內，可故意打亂某個 `.cs` 檔的縮排再存檔，確認會被 CSharpier 自動排版回來。

---

## 常見問題

**Q：存檔沒有自動格式化？**
確認已安裝 `csharpier.csharpier-vscode` 擴充，且 `.config/dotnet-tools.json` 內的 CSharpier 已 `dotnet tool restore` 還原。

**Q：存檔後排版怪怪的 / 反覆跳動？**
多半是 C# Dev Kit 的格式化器在搶。檢查 `.vscode/settings.json` 的 `"[csharp]".editor.defaultFormatter` 是否為 `csharpier.csharpier-vscode`。

**Q：建置時冒出 IDE0055 警告？**
確認 `.editorconfig` 內有 `dotnet_diagnostic.IDE0055.severity = none`。

**Q：想一次格式化整個既有程式碼庫？**
執行 `dotnet csharpier format .`。建議**獨立成一個 commit**，並把該 commit SHA 加進 repo 根目錄的 `.git-blame-ignore-revs`，避免大量重排汙染 `git blame`：

```bash
git rev-parse HEAD >> .git-blame-ignore-revs
git config blame.ignoreRevsFile .git-blame-ignore-revs
```

---

## 相關檔案

| 檔案 | 說明 |
| --- | --- |
| `.editorconfig` | 程式碼風格 / 命名規則 + 停用 IDE0055 |
| `.config/dotnet-tools.json` | 本機工具版本鎖定（CSharpier、dotnet-ef） |
| `.vscode/settings.json` | CSharpier 預設格式化器 + 存檔自動格式化 |
| `.vscode/extensions.json` | 推薦擴充清單 |
| `.vscode/tasks.json` | `format` / `format:check` / `format:style` 工作 |
| `.devcontainer/devcontainer.json` | 還原本機工具、安裝 CSharpier 擴充 |

---

## 參考資料

- [CSharpier 官方文件](https://csharpier.com/docs/About)
- [CSharpier — Configuration](https://csharpier.com/docs/Configuration)
- [CSharpier — Integrating With Linters](https://csharpier.com/docs/IntegratingWithLinters)
- [.NET 程式碼風格規則選項（EditorConfig）](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/code-style-rule-options)
- [使用 EditorConfig 定義一致的程式碼風格](https://learn.microsoft.com/visualstudio/ide/create-portable-custom-editor-options)
