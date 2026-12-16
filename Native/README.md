# Skyrelay Native — 云海哨塔

Unity Hub 添加当前目录，用 Unity 6000.7.0f1 打开 `Assets/Scenes/SampleScene.unity`，按 Play 启动风汐港。场景在运行时生成，编辑模式下只看到灯光、相机和 XR Origin 是正常现象。桌面用鼠标先点蓝色塔再点目标，右上角选关。头显使用扳机选择、双手握持调整沙盘（PICO 实机待测）。

这是独立的原生 C# 试移植版，不使用 WebView。首次打开时 Unity Package Manager 从 GitHub 获取 PICO XR 6.3.2，版本由 packages-lock.json 锁定。无需运行 Web 服务器。预览图在仓库根目录的 assets 中。

## 战术试玩

- 用扳机依次点选蓝塔和目标，或按住扳机从蓝塔拖向目标再松开。鼠标同样支持点选和拖动。指向目标可看预计人数、路损和航程；路线受阻时保留起点，点空白取消。PICO OpenXR 优先用 `pointer` 瞄准，双手握持始终按握把位置调整沙盘。
- 左下「多选」后逐个点蓝塔，再点一次可移除。选完可直接点敌塔或中立岛；联合增援时，先点「定目标」再点另一座蓝塔。也可用 A / X 指向蓝塔加选或取消（桌面 Shift + 左键），然后用扳机或左键发令。所有可达小队同一时刻出发，各自计算攻防、航程与派兵次数；受阻的塔会标示「留守」，不扣兵或次数。第 11 关可试两座蓝塔合攻中间的盾塔。
- 金格表示可用派兵次数，青色进度每 5 秒补一格。每塔最多两格，每次派出一半，换旗后从零开始。预览按已出发小队的预计碰墙顺序计算，后续拦截、临时增援等仍可能改变结果。
- 米白色兵力牌代表中立岛。顶部两枚城堡图标显示我方与所有对手各自的据点总数。金色流动箭头代表进攻，薄荷绿代表增援，橙红色提示会晚到或仅能清障。航线和队伍共用飞行曲线。沙盘上方的战报会避让附近的兵力牌，数字本身仍是瞄准点。
- 争夺中立岛需 2.4 秒，已有归属的塔需 4 秒。红色预警表示敌军正在逼近，金条显示本轮剩余时间。指向受袭友塔可查看援军预计提前或晚到多久；晚到仍可出兵，但可能变成反攻。多方混战显示最强一方的进攻战力。
- 开战前点右下切换「轻松 / 标准 / 强敌」。轻松偏单塔决策，标准会组队攻城，强敌还会预判交叉拦截、牵制和追击分兵后的薄弱点。不随难度调整产兵、派兵上限、冷却或决策间隔。战中可打开航图，左下切换「战术 / 征服」，右下选难度，再点关卡生效；点「返回」不改变当前对局。
- 征服：黎明堡需拿下中立盾塔。其他地图消灭所有敌塔和在途敌军即胜，不要求清空中立岛。
- 战术（默认）：第 8 关四座哨所联手进攻，守住晶塔 60 秒或提前消灭所有敌人。第 12 / 22 关分别累计控制晶塔 30 / 40 秒，各阵营单独计时，失守不清零；消灭对手并占有晶塔也可获胜。第 15 关首令触发红堡从 36 人中派出 18 人，前哨不能丢，45 秒内送达至少 24 名援军并解除围攻。第 19 关夺取金环标记的工坊主城即胜。其他地图规则不变。
- 风汐港开局从左侧蓝堡向港口派一队。第一次换蓝旗后，立即再从蓝堡指向港口，观察「能赶上」何时变为「晚」。重开后分别尝试及时增援和不增援。

这里的修改属于 Unity 源码；仓库根目录的 Gradle 预编译包不会自动更新。发布前需重新导出，不要用旧包判断本次修改是否生效。

## 美术资源

字体和界面纹理由 `Tools/deck.py` 烘焙，游戏运行时不依赖系统字体。新增文案或关卡名后，在安装了 Pillow、NumPy、SciPy 的 Python 环境中运行 `python3 Tools/deck.py ../build/atlas`，目录需预先创建。首次生成会从 Google Fonts 下载并校验 Noto Sans SC 和 Nunito，授权见 `Assets/Skyrelay/Resources/DeckLicences.txt`。脚本自动收集中文，新增拉丁字母或特殊符号需同时更新字符集。提交重新生成的 `Deck.bytes` 和 `DeckArt.png`，不用提交字体缓存。

新部件已烘焙进 `Assets/Skyrelay/Resources/Regalia.bytes`，无需联网或安装 Blender 即可运行。若要重新生成，在本目录执行 `blender --background --factory-startup --python-exit-code 1 --python Tools/enamel.py`（已用 Blender 5.2.1 验证）。可编辑源文件输出到仓库 `build/Skyrelay-Enamel.blend`。城堡和旗帜的双色釉料由阵营决定；风汐港和风车岛易主时沿用原建筑。尾迹、蒸汽、星芒和增援波纹共用一个动态网格。

## 验证

关闭编辑器后，在工程根目录运行：

```sh
SKYRELAY_PREVIEW_OUTPUT="$PWD/Windport.png" /Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" -executeMethod Skyrelay.EditorTools.SkyrelayPreview.CaptureCommandLine -logFile "$PWD/preview.log"
```

检查风汐港和 22 张战役地图的初始射线、首单、等待状态、第一关胜利、特殊目标结算、增援时限、易主恢复、连续破墙、联合预览、AI 集结和防守、最后一队敌军与拖动派兵。图片输出目录还会生成 `Approach.png`、`Defence.png`、`Relief.png`、`Held.png`、`Map.png`、`Joint.png`、`Squadrons.png` 和章节预览。`SeatedLeft.png` 和 `SeatedRight.png` 检查第 20 关同一工坊的派兵预览在两个坐姿视点下是否挡住后排数字。这不是头显测试或完整战役通关验证。

## 美术来源与差异

美术和航线基于 WebXR `b2a7240`，预生成到 Resources 中。只有更新资源时才需要相邻的 `../skyrelay-vibelab`、其 npm 依赖和 Playwright Chromium。运行 `node Tools/bake.mjs` 可重新生成网格、天空和地图；导出时会调整云的朝向以避免六面天空接缝，Web-reference.png 仅作构图对照。

天空为分章节全景，城镇、港口按导出时的模型呈现，不包含完整动态天气、港口修复和居民系统。战斗基于早期 Unity 版，已接入地图阻挡和消耗，AI、空战、音效和存档尚未做 Web 版一致性验证。尚未包含巨人试炼及独立的无港自由战入口。不作为已完成的参赛交付版本。
