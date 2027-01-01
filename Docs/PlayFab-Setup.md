# Eco-Quest 云存档接入指南（PlayFab）

## 现状 → 目标

改动前，游戏的所有账号和存档都在**本机**（`accounts.json`、`profile_<名字>.json`、`PlayerPrefs`），换设备无法登录同一账号。

改动后：

- **账号**（用户名 + 密码）由 PlayFab 云端管理，任何设备都能用同一账号登录。
- **游戏状态**（头像/等级/种子/装饰/成就/剧情标记、关卡中途进度、垃圾图鉴、教程、地图解锁）打包成一份 JSON，登录时从云端拉取、保存时自动推送。
- 本地文件仍是**缓存**；没有配置 Title ID 或断网时，自动回退到原来的纯本地行为（现有功能与 PlayMode 测试不受影响）。

## 你需要做的一件事：拿到 Title ID

1. 打开 <https://developer.playfab.com>，登录（微软账号）。
2. 左侧 **My Studios & Titles** → **New title**，给游戏起个名（例如 `EcoQuest`）。
3. 进入该 Title，复制右上角/设置页的 **Title ID**（4~5 个字符，例如 `A1B2C`）。
4. 把 Title ID 粘贴到：
   `Assets/_EcoQuest/Scripts/Core/PlayFabConfig.cs` 里的
   `const string TitleIdOverride = "";`（改成 `"A1B2C"`）。

   > 也可不放代码里，改为在 `Assets/_EcoQuest/Resources/` 放一个 `PlayFabConfig.json`，内容
   > `{ "titleId": "A1B2C" }`。两者留空则不启用云端。

5. 回到 Unity，等编译完成，直接运行即可：注册/登录现在走 PlayFab。

## 行为说明

- **注册**：只填用户名 + 密码（密码 ≥ 8 位）。PlayFab 需要一个邮箱，代码自动合成 `<用户名>@ecoquest.local`（不会发送邮件）。想给账号绑定真实邮箱以便找回密码，可用 PlayFab 的 `AddOrUpdateContactEmail` 接口。
- **登录**：用户名 + 密码，跨设备通用。
- **云存档**：登录成功即拉取云端进度；任何存档改动会在约 2 秒后自动去重推送一次；退出登录/退出程序时也会尽力补推一次。
- **记住我**：仍是**本机**行为（记住列表 + 免密自动登录）。免密自动登录复用本机保存的会话票据（约 24 小时有效，过期后需重新输入密码）——换到新设备首次登录仍需输入密码，这符合“记住我”的语义。

## 新增/改动的文件

新增：

- `Assets/_EcoQuest/Scripts/Core/PlayFabConfig.cs` —— Title ID 配置
- `Assets/_EcoQuest/Scripts/Core/PlayFabClient.cs` —— PlayFab Client REST 客户端（UnityWebRequest，跨平台）
- `Assets/_EcoQuest/Scripts/Core/CloudSave.cs` —— 会话、云存档拉取/推送、防抖、记住我

改动：

- `Assets/_EcoQuest/Scripts/UI/AccountManager.cs` —— 注册/登录改为异步并委派云端，保留本地回退
- `Assets/_EcoQuest/Scripts/UI/RegisterPanel.cs` —— 异步登录流程 + 错误提示 + 防重复提交
- `Assets/_EcoQuest/Scripts/UI/LoginMenu.cs` —— 异步自动登录
- `Assets/_EcoQuest/Scripts/UI/PlayerProfile.cs` —— 新增 `Import`（云端覆盖本地）与存档打脏标记
- `Assets/_EcoQuest/Scripts/UI/LevelProgress.cs` / `TrashCodex.cs` / `VictoryScene.cs` / `Level1/LevelTutorial.cs` / `Level1/Level1Game.cs` —— 导出/导入云端字段 + 打脏标记

## 说明 / 限制

- 云端按「一个账号一份 JSON」保存，玩家数据 key 为 `save`，符合 PlayFab 免费额度。
- 「自定义昵称唯一性」（`PlayerProfile.IsNameTaken`）仍只对**本机已认识的账号**生效（PlayFab 客户端 API 无法列出全服账号）；登录名的“重名”则由 PlayFab 注册接口直接判重。
- 游客（不登录直接玩）进度仍然只在本机，不会上云。
