# 刺猬的四季（Hedgehog Seasons）

PICO 头显上的 MR 解谜小游戏。小刺猬“栗子”要沿着一座悬浮的毛毡浮岛走回家，路上有河、断崖、蜂巢、冰瀑等机关。玩家竖起大拇指转动手腕来切换四季：冬天河面结冰可以走过去，夏天藤蔓长高可以爬上坎，秋天大雁飞过可以载它过谷……每个季节都会改变整座岛的样子。全程只用手势和眼动操作，没有手柄。

![封面](Docs/进度截图/封面_中文.png)

![同一座浮岛的四季](Docs/进度截图/地编v4_四季.png)

## 当前进度

- 4 章 20 关，全部可通关；每关都有求解器算出的最少换季次数，用来评三星。
- 20 关自动回放测试全部通过（`SijiAutoTest`，自动按求解器的解操作并检查是否到家）。
- 最后一关有完整片尾：栗子到家，家人在门口迎接，然后四季各轮一遍。
- 中英双语界面，带 1-1 全交互教程。
- 已在 PICO 头显真机上装机测试，版本 0.1.1118。

## 环境要求

| 项目 | 版本 |
| --- | --- |
| Unity | 6000.5.5f1 |
| 渲染管线 | URP 17.5 |
| PICO Unity SDK | 6.0.0（**仓库里不含**，见下文） |
| 目标平台 | Android（PICO 头显），需要手部追踪和眼动 |

PICO SDK 在 `Packages/manifest.json` 里用的是本机路径：

```
"com.bytedance.pico.xr": "file:/Users/ld/Library/PICO/UnitySDK/6.0.0/PICO-Unity-SDK/XR"
```

在别的电脑上打开工程前，先从 PICO 开发者网站下载 SDK 6.0.0，再把这一行改成你本机的路径。

## 怎么运行

1. 用 Unity Hub 打开本目录。第一次打开会重新导入资源，需要一段时间。
2. 打开场景 `Assets/_Siji/Scenes/Main.unity`，点 Play，就能在编辑器里玩。
3. 打 Android 包：菜单栏里的“打包 APK（PICO）”，或者用命令行
   `Unity -batchmode -quit -projectPath <工程路径> -buildTarget Android -executeMethod Siji.EditorTools.SijiBuild.BatchBuild`。
   注意：安卓打包不支持带中文的工程路径，需要放在纯英文路径下打包。

## 目录结构

| 路径 | 内容 |
| --- | --- |
| `Assets/_Siji/Scripts/Logic` | 纯玩法逻辑：关卡数据、四季规则、刺猬行走、求解器。不依赖 Unity 表现层，可以单独测试 |
| `Assets/_Siji/Scripts/Runtime` | 表现层：浮岛生成、16 种机关的四季表现、刺猬动作、手势和眼动输入、毛毡 UI、音频 |
| `Assets/_Siji/Scripts/Editor` | 编辑器工具：打包、截图、预览、P2 模型导入、穿模和踏空巡检 |
| `Assets/_Siji/Resources` | 运行时加载的道具预制体、UI 贴图、音频、着色器母材质 |
| `Assets/_Siji/Art` | 毛毡纤维贴图、字体、应用图标 |
| `Tools/` | Python 工具：Blender 程序化建模（刺猬、树、道具）、P2 模型修复和减面、毛毡贴图制作、音频合成 |
| `Docs/` | 迁移计划、音频署名、开发过程截图 |
| `ArtSource/` | 刺猬的 Blender 源文件 |

## 美术做法

- 风格是羊毛毡、木头和纸艺，像一本绘本。
- 主角刺猬和大部分道具是用 Blender 脚本程序化建模的（`Tools/blender_*.py`）；部分道具由 Tripo P2 生成，再经过修复、减面和顶点色处理。
- 毛毡质感来自一张羊毛毡微距照片做成的无缝纤维贴图，加上多层“绒毛壳”着色器，近看能看到纤维。
- 浮岛、小路、崖面、水道都是按关卡数据实时生成的网格。
- 不用骨骼动画，所有动作都是程序化的。

## 素材与署名

- **出品**：Tripo XR。封面布标和启动画面上的 TRIPO 标志是 Tripo 的品牌标识，只用于出品署名。
- **背景音乐**：OpenGameArt 上的 CC-BY 4.0 曲目，作者和链接见 [Docs/音频署名.md](Docs/音频署名.md)。
- **环境声循环**：本项目程序合成（`Tools/audio_build.py`）。
- **字体**：站酷快乐体（ZCOOL KuaiLe）、Liberation Sans，均为 SIL OFL 开源授权。
- **音效**：来源见 [Docs/音频署名.md](Docs/音频署名.md) 和 `Tools/audio_manifest.tsv`。
