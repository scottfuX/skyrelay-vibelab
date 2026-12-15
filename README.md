# 云海哨塔 · Skyrelay

![风汐港实机画面：飞越群岛的云鲸与红蓝双方的七岛沙盘](./cover.webp)

一款单人 3D 沙盘策略游戏。先点蓝色城堡，再点目标岛，派出一半驻军。第一队出发前，战局不会推进，可以先转动沙盘看看航线。

这是完整的 **WebXR 浏览器版**，支持鼠标、触屏和 VR 手柄。无需 Unity，不是 Vibe Lab 的 Android 导出工程。

## 开始游戏

需要 Node.js 22.13+ 和支持 WebGL 2 的浏览器。

```sh
npm ci
npm run dev -- --port 5176 --strictPort
```

打开 [本地游戏](http://127.0.0.1:5176/)。首次进入风汐港，左上角的地图按钮可切换模式和音效。浏览器在本地保存上次选择的战役或普通自由战、星砂、最佳用时和声音偏好，不保存进行中的战局。

- [风汐港](http://127.0.0.1:5176/?harbor=1)：守住灯塔岛，观察港镇在战斗中撤离、修缮。开战前可以[在黄昏观鲸](http://127.0.0.1:5176/?harbor=1&sky=dusk&view=whale)。天色可在航图中切换，不影响战局。
- [七岛自由战](http://127.0.0.1:5176/?level=0)：抢占中央晶塔，夺下红方所有据点并击退在途小队。
- [五章战役](http://127.0.0.1:5176/?level=1)：22 关全部开放。从黎明堡练习派兵，在[四旗之争](http://127.0.0.1:5176/?level=6)抢占中路，在[破晓关](http://127.0.0.1:5176/?level=17)分兵破墙，最后在[天穹之巅](http://127.0.0.1:5176/?level=22)争夺高空航线。
- [巨人试炼](http://127.0.0.1:5176/?trial=1)：四张雾境地图。占领星灯后再点一次，揭开新区域。每盏灯提供一次赐福，给蓝塔增援 6 人、增兵速度翻倍 8 秒。

## 操作与规则

- 鼠标拖动旋转，滚轮缩放，右键平移。触屏单指旋转，双指缩放或平移。点「近看」观察选中据点，按 `Esc` 返回全景。`P` 暂停，`B` 使用赐福。
- 选蓝塔再点友塔增援，点中立塔或敌塔进攻。每塔最多存两次派兵机会，每 5 秒恢复一次；刚易主的塔从零次开始。
- 敌对小队相遇会停下交战。攻方抵达后有 2.4 秒争夺期，援军可以改变战果。平局不换旗。
- 晶塔双倍增兵，盾塔有驻军时抵消 2 点进攻，工坊小队每 5 人抵达增加 1 点战力。木箱和中途据点阻挡直飞，木墙和荆雷消耗兵力。第 11、19、22 关可从瀑布高台越过矮峰直达另一座高台。

## 发布与 VR

`npm run build` 生成 `dist/`。将其内容部署到 HTTPS 静态站点即可，支持根路径和项目子路径。不需要上传源码、依赖或开发证书。不要用 `file://` 直接打开页面。

在支持沉浸式 WebXR 的头显浏览器里打开站点，点「进入 VR」。用扳机先点蓝塔再点目标，或按住扳机拖到目标后松开。双手握住侧键可移动、旋转和缩放沙盘，松开后恢复战局。单手按放侧键回正。

本地 PICO 试玩可用两种方式：

1. USB 调试授权后运行 `adb reverse tcp:5176 tcp:5176`，在头显打开 `http://localhost:5176/`。结束后用 `adb reverse --remove tcp:5176` 取消转发。
2. 同一局域网内，在 Mac 上运行 `npm run cert:https`，再用 `npm run dev:https -- --port 5176 --strictPort` 代替普通开发服务器。只在自己的测试头显上信任 `certs/skyrelay-ca.cer`，`npm run cert:pico` 可通过 USB 打开安装流程。用终端显示的 HTTPS 地址访问。不要分享 `certs/` 中的私钥，测试结束后可移除该 CA。

## 验证与素材

```sh
npm test
npm run check:campaign
npx playwright-core install chromium
npm run build && npm run check:ui
FIRST=1 LAST=1 npm run check:browser -- --harbor --dispatch --combat
FIRST=1 LAST=1 npm run check:browser -- --mobile --harbor
HARBOR=1 COMBAT=1 TRIAL=1 npm run check:xr
```

`check:campaign` 模拟全部战役；`check:browser` 去掉 `FIRST`、`LAST` 可连续实战，追加 `--trials --bless` 可测试巨人试炼。`check:xr` 使用 IWER 模拟双眼和手柄，不能替代真机测试。

`levels.json` 按航图顺序定义 22 张为《云海哨塔》单次派兵玩法设计的战役地图，包含坐标、高度、初始驻军、障碍和奖励。巨人试炼单独定义在 `trials.js`。修改地图后运行 `npm test` 检查可达性，再运行 `npm run check:campaign` 验证通关。

模型和远景贴图已包含在 `models/`。只有重新制作时才需要 Blender 5.2（`tools/build_models.py`）或 Python、NumPy 和 OpenCV（`tools/paint_sky.py`）。
