# 山河 1931–1945：Unity 原型

这是开发中的原型，不是可直接发布的完整游戏。

- `Shanhe.Unity`：主 Unity 原型。
- `Unity动作小样-候选比较\Unity工程`：独立的士兵动作比较工程；恢复起身与接回控制器的方案仍属实验。
- `Unity动作小样-混合转身候选\Unity工程`：较早的转身动作实验。
- `山河1931-1945-复刻设计文档-v3.md`：游戏设计文档。

## 公开仓库与素材

**克隆后不能保证直接编译、运行或复现本地场景。** 为遵守素材许可，仓库不包含 Kevin Iglesias 动作包源文件、Fab 角色候选模型和 CMU 动作 FBX；也不包含由受限角色绑定生成的 ACCAD 派生 FBX、构建产物、录屏和本地参考图。部分 Unity `.meta` 保留以维持已有引用，但它们不包含模型本身。

需要这些素材的开发者应依据各自许可，从原作者获取并按原路径导入，保留原始 GUID；动作比较工程还需要 Kevin Iglesias 包中的脚本。CMU 源动作及转换记录见 `Unity动作小样-候选比较\Unity工程\ASSET_SOURCE.txt`。这些恢复步骤尚未在全新克隆中验证。

其他第三方素材遵循各自的许可证，不因放入本仓库而统一授权。来源、署名及限制见 `Shanhe.Unity\ThirdPartyNotices.txt`、各素材目录的许可说明和动作比较工程的 `ASSET_SOURCE.txt`。

## GitHub CLI 推送

Windows 下可使用 `scripts\push-as-chen7yu.cmd --check` 检查本地 Git、目标仓库及 GitHub CLI 已保存的 `CHEN7YU` 身份；去掉 `--check` 后才会推送当前分支中已提交的内容。脚本只允许目标仓库 `CHEN7YU/1931-1945-v2`，不会提交代码、强制推送或切换全局账号，也不需要在 Copilot App 中登录 GitHub。
