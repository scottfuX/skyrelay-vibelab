# Skyrelay Native — 云海哨塔

Unity Hub 添加当前目录，用 Unity 6000.7.0f1 打开 `Assets/Scenes/SampleScene.unity`，按 Play 启动风汐港。场景在运行时生成，编辑模式下只看到灯光、相机和 XR Origin 是正常现象。桌面用鼠标先点蓝色塔再点目标，右上角选关。头显使用扳机选择、双手握持调整沙盘（PICO 实机待测）。

这是独立的原生 C# 试移植版，不使用 WebView。首次打开时 Unity Package Manager 从 GitHub 获取 PICO XR 6.3.2，版本由 packages-lock.json 锁定。无需运行 Web 服务器。预览图在仓库根目录的 assets 中。

## 验证

关闭编辑器后，在工程根目录运行：

```sh
SKYRELAY_PREVIEW_OUTPUT="$PWD/Windport.png" /Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" -executeMethod Skyrelay.EditorTools.SkyrelayPreview.CaptureCommandLine -logFile "$PWD/preview.log"
```

检查风汐港和 22 张战役地图的初始射线、首单、等待状态、第一关胜利，然后渲染预览。并非头显测试或完整战役通关验证。

## 美术来源与差异

美术和航线基于 WebXR `b2a7240`，预生成到 Resources 中。只有更新资源时才需要相邻的 `../skyrelay-vibelab`、其 npm 依赖和 Playwright Chromium。运行 `node Tools/bake.mjs` 可重新生成网格、天空和地图；导出时会调整云的朝向以避免六面天空接缝，Web-reference.png 仅作构图对照。

天空为分章节全景，城镇、港口按导出时的模型呈现，不包含完整动态天气、港口修复和居民系统。战斗基于早期 Unity 版，已接入地图阻挡和消耗，AI、空战、音效和存档尚未做 Web 版一致性验证。尚未包含巨人试炼及独立的无港自由战入口。不作为已完成的参赛交付版本。
