# UI 与进度补测记录

## 本轮状态

新增 Assets/Tests/PlayMode/UI/UIProgressTests.cs 及 meta。14 组、21 条展开用例。所有当前 PlayMode 测试源文件使用 Unity 2022.3.62f1 所带 C# 编译器编译成功；本轮没有由助手执行 Unity Test Runner。运行结果待用户填写，不计为通过。生产脚本、场景和项目设置未修改，也未提交或上传。

打开空场景，退出运行状态，在 Test Runner → PlayMode 选择 UIProgressTests → Run Selected，或按 UI_Progress 分类过滤。不要在登录页、Home、Map 或实际关卡运行夹具。

## 新增自动化检查

| 组 | 对应脚本 | 检查重点 |
| --- | --- | --- |
| UP_T01 | PlayerProfile.cs | 默认资料、写入后重新读取、两个测试身份隔离 |
| UP_T02（4 例） | PlayerProfile.cs | 头像 ID 解析、等级限制与解锁边界 |
| UP_T03（4 例） | Achievements.cs、PlayerProfile.cs | 错误分类／重生四种组合的奖励；统计、进度及账号隔离 |
| UP_T04（2 例） | Achievements.cs | 无效关卡不授予成就、不产生资料文件 |
| UP_T05 | LevelProgress.cs | 已分类与背包内容保存／读取、关卡隔离、账号隔离、清除 |
| UP_T06 | LevelSavePrompt（位于 LevelProgress.cs） | Begin 只保留快照，不立即写盘；原集合或物品改变不影响快照；Clear 清除待确认状态。不调用真实页面跳转 |
| UP_T07 | TrashCodex.cs | 重复解锁、重新加载、账号间隔离 |
| UP_T08 | TrashCodex.cs | 新条目通知已读状态持久化及账号隔离 |
| UP_T09 | CodexBook.cs | 空书前后翻页边界、打开关闭 |
| UP_T10 | CodexBook.cs | 快速连续翻页防重复、暂停期间动画、翻页中关闭再打开后的状态 |
| UP_T11 | ProfilePanel.cs | 锁定头像不可选择、空白姓名不能保存、关闭后未保存编辑被丢弃 |
| UP_T12 | AchievementsPanel.cs | 开关面板、重新打开回介绍页、没有残留 busy 状态。不验证完整翻页动画和奖励显示 |
| UP_T13 | ProfilePanel.cs、PlayerProfile.cs | 有效保存头像／性别／年龄，保存事件一次，重新读取结果 |
| UP_T14 | HomeMenu.cs、CodexBook.cs | 真实 Home 按钮绑定能够打开图鉴，再关闭。不是实际 Home 场景加载测试 |

夹具使用真实 UI 组件，但只有字体使用项目资源；图片大多使用组件允许的默认显示，数据来自临时对象。不能据此声称实际排版、图片遮挡、全部图鉴内容和屏幕点击区域已经验证。

## 测试数据隔离

- 使用每例新建的唯一 EQTest_ 身份，直接设置受控静态身份，不注册、不登录、不注销真实账号，不写 accounts.json。
- 只写临时身份对应的 profile 文件、图鉴键及关卡进度键。创建前断言不存在，清理仅删除这些精确路径／键，不递归删除目录。
- 保存并恢复原身份、资料和图鉴缓存、成就状态、待保存快照及 Time.timeScale。
- 不删除旧的全局图鉴键。UP_T07／08 如检测到旧全局图鉴数据，会标为 Inconclusive，提示在干净测试环境验证迁移，避免为补测删除历史数据。
- 不修改系统或游戏音量，不调用真实退出／注销／页面加载。
- 测试应正常运行并完成 TearDown；如果编辑器强制退出，临时 EQTest_ 文件可能遗留，但不应覆盖真实账号。

## 旧测试与版本边界

旧 InventoryTests 等夹具仍有使用 EcoQuest.TrashCodex.v1 全局键和旧缓存结构的代码。当前生产版本已改为按账号保存，旧夹具的隔离及持久化预期需要另行适配；此前的通过结果不能直接作为新版图鉴通过的证据。本轮先运行新 UIProgressTests，不建议为了补测直接 Run All 旧测试。

图鉴的需求也已演变：前轮为全游戏共享，本版代码为同一账号跨关卡共享、不同账号隔离。UP_T07／08 针对当前代码注释所声明的按账号行为验证；报告应说明最终需求，不能混用两种版本的结论。

## 尚无专项自动化或仍需人工补充的脚本

| 范围 | 脚本 | 已有检查与剩余内容 |
| --- | --- | --- |
| 注册与登录 | AccountManager.cs、LoginMenu.cs、RegisterPanel.cs | 新测试只借用临时身份，不测试真实注册、登录、记住账号和注销流程；用测试账号手动操作 |
| 保存后的完整返回流程 | LevelProgress.cs、HomeMenu.cs、Level1Game.cs、LoadingScreen.cs | 补测保存数据及快照，未执行 CommitAndSaving／DiscardAndLoading，也未验证关卡实际恢复垃圾对象 |
| 资料与成就完整页面 | ProfilePanel.cs、AchievementsPanel.cs | API 状态与部分按钮已补；真实图片、实际取消按钮延时、重名检查及成就页翻页／解锁效果仍需人工 |
| 教程 | HomeTutorial.cs、LevelTutorial.cs | 关卡教学前轮有检查，Home 新手引导尚无本轮专项自动化；新增／修改后的版本需重走 |
| HUD 与提示 | InventoryUI.cs、GuideFade.cs、UnlockNotice.cs | 既有前景网格测试、UI 输入测试及实际 HUD 检查覆盖部分；新解锁提示队列、所有背包文本同步和淡化视觉仍需人工 |
| 音频 | MusicPlayer.cs、LevelAudio.cs、GameSettings.cs | 拾取／潮汐等测试有部分音源触发检查，不等同全部听感和跨页面音乐／滑块持久化；需人工试听 |
| 开场与结尾 | IntroCutscene.cs、TitleReveal.cs、EndingDirector.cs、CreditsRoll.cs、CreditWalkRig.cs | 页面目标配置检查不能证明演出可完整结束。完整演出、字幕、按钮和返回路径仍需人工 |
| 装饰效果 | ButtonJuice.cs、ButtonHoverBoot.cs、HomeIconMotion.cs、BookIconFlip.cs、BookIconWobble.cs、FloatingStone.cs、PicnicAnim.cs、ConfettiPopper.cs、FireworkShow.cs、FallingStuff.cs、FlyingPiece.cs、LoginCameraFit.cs | 无专项行为用例；通过实际页面观察悬停、缩放、画面适配与特效，不为每个装饰脚本单独建自动化测试 |
| 数据与接口 | LevelConfig.cs、TrashData.cs、TrashCategory.cs、IInteractable.cs、InteractableBase.cs | 已作为配置／数据／交互契约参与现有测试，不单列完整脚本测试通过结论 |

上表是覆盖边界，不是认定这些脚本有 Bug。账号存储异常、全部机型和分辨率、音频听感及演出时序没有因本轮编译通过而自动获得验证。

## 优先风险

1. 账号隔离：图鉴和关卡进度都改为按账号保存，需同时检查资料、成就与缓存切换。新用例测试其中数据层；真实登录切换由人工补。
2. 旧测试误改数据：旧全局图鉴夹具尚未适配，不将历史通过结果沿用到新版本。
3. 保存恢复路径：数据读写通过不等于场景中垃圾／背包／分类 UI 恢复正确。重点走 Yes、No、Esc 三条实际路线。
4. 待保存快照没有记录所属账号，实际提交使用提交时账号。只有能在待确认期间换账号才会产生跨账号写入风险；需要检查真实弹窗是否阻止注销／切换，不直接判 Bug。
5. 图鉴／成就翻页与关闭：动画协程可能残留 busy 或半页状态，新测试覆盖图鉴；成就页面完整动画由人工补。
6. 重复通关奖励：Achievements.LevelCleared 会重置本次错误标记，直接重复调用可能产生不同奖励；实际出口已阻止重复完成，延续前轮按可达路径验证的判断，不另报已确认缺陷。

## 人工补测步骤

使用专门的测试账号 A、B，不清空真实账号。

| ID | 步骤 | 预期 |
| --- | --- | --- |
| SUP-M01 登录入口 | 新建测试账号 A → 注销 → 正常登录 → 勾选记住账号 → 重启并检查入口 → 取消记住账号后复查 | 按页面规定进入正确页面；记住账号状态正确；无真实账号数据被修改 |
| SUP-M02 保存 Yes | A 进入 L2，拾取一件、分类另一件 → 返回 Home → 选择 Yes → 再进同关 | 背包、已分类进度及场景垃圾与保存时一致；不会重复生成或重复计数 |
| SUP-M03 保存 No／Esc | 先建立一次已保存进度 → 改变进度 → 返回并选 No，再进入；另一次用 Esc 取消保存 | 本次更改不覆盖原已保存进度；取消提示后页面和控制正常。确认设计是否需要保留旧存档，存在歧义时先记录 |
| SUP-M04 账号与关卡隔离 | A 保存 L2、解锁一项图鉴及成就 → 注销登录 B → 检查同关及图鉴／成就 → 返回 A；另查 A 的 L3 | B 不继承 A 进度；A 数据保留；L2 不覆盖 L3。待保存提示打开时检查是否能误触注销，若可切换账号须核对保存归属 |
| SUP-M05 资料页面 | 改头像、年龄、性别和自定义姓名 → 不保存关闭 → 重开；再保存并重启；试与另一账号同名 | 未保存内容不写入；保存后显示正确；锁定头像不可选；重名处理符合页面提示 |
| SUP-M06 图鉴与成就 | 从 Home 实际按钮打开 → 翻到末页 → 反复前后翻 → 动画中关闭重开；获得新条目／成就后再开两次 | 无半页／卡住；解锁内容正确；新条目提示符合一次性显示规则；文字和图片清晰 |
| SUP-M07 教学与提示 | 测试账号首次进入 Home → 完成引导 → 重进 Home；垃圾首次拾取连续触发提示，开关暂停／设置 | 引导步骤和入口可完成；已完成后按设计跳过；提示不阻挡操作、不会无限堆积 |
| SUP-M08 声音与演出 | 从 Login 正常进入，完整观看开场；Home → Map → 关卡往返试听；最终完整播放 Ending／Credits；实际点击可用按钮 | 无重复背景音乐或缺失关键提示；音量设置生效；演出能完成，页面有正确出口或符合设计的结束状态 |

## 报告覆盖表补充建议

保留此前六个功能分类，另在“背包、分类与通关”纳入 LevelProgress.cs、PlayerProfile.cs、Achievements.cs 的已验证部分；在“界面显示与页面连接”纳入 CodexBook.cs、ProfilePanel.cs、AchievementsPanel.cs 的本轮受控 UI 检查。执行成功后才能将这些新用例写为已验证。上述人工路线未执行时仍标待查，不写为全部 UI 或全部账号流程通过。
