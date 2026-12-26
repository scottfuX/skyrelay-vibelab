# 云海哨塔 · Skyrelay

用裸手捏住蓝塔，拖到目标岛再松手，就能派出一半驻军。手柄可用扳机点选或拖动。双手在空处捏合或同时按住左右握把，可以移动、缩放和旋转沙盘。首次进入有两节可跳过的基础练习，之后是风汐港和 28 关战役。首次进入第 8 关时可选修两节手牌课。

## 0.4.1 雾海群岛

从「选关」进入「新群岛」，直接选择第 23 关「雾灯浅湾」。点「合兵」，指向标有「得星探」的岛屿预览，再选中目标发令。首次夺下该岛后，把星探拖到远方的雾岛上松开，周围会亮起 12 秒。后排够不着时可开启「近控」，看选岛亮环确认目标。

- **0.4.1**　展开第 22–28 关的大地图，错开兵力标牌。拖回起点松手可取消派兵，边缘岛屿也能接收全局牌。
- **0.4.0**　新增第 23–28 关，最多 16 座岛。占领星灯可拓宽视野，云渡能打开指定山路。留意风暴和月蚀的预告。第 8 关起，双方争夺一次性奖励点获得手牌。捏住可派兵的塔或手牌、进入合兵时战局放慢至四分之一速。暂停后可预排四道指令，继续时依次复核并执行。
- **0.3.2**　猫爪换用连续的掌面与趾垫，跟随手指弯曲。
- **0.3.1**　「选关」的「换手」里增加猫爪。抬头能看到飞艇、鸟群和巨鲸，胜利时有五朵烟花。

详见 [Unity 工程与操作说明](Native/README.md)。

## 工程

- `Native/`：Unity 6000.7.0f1 工程。Unity Hub 添加此目录，打开 `Assets/Scenes/SampleScene.unity` 并按 Play。首次打开需要获取锁定版本的 PICO XR SDK。
- 仓库根目录：为 Vibe Lab 预编译的 Android Gradle 导出。包名 `com.fuguangtao.skyrelay`，版本 `0.4.1`（版本号 20），ARM64，最低 API 29。资源与 IL2CPP 已编译，修改 Unity 源码后需要重新导出。不要把 SDK 路径、签名材料或 APK 提交到 Git。
- [WebXR 原版](https://github.com/scottfuX/skyrelay-vibelab/tree/archive/webxr-b2a7240)：保留网页版、巨人试炼和原始美术生成工具。原生版采用分章全景天空，尚未复刻全部动态环境和港口模拟。

## 本地打包

使用 Unity Hub 安装 Android Build Support、SDK、NDK 和 OpenJDK。macOS 下将 `UNITY_EDITOR_DIR` 设为 Unity Hub 中该版本的安装目录，从仓库根目录执行以下命令。

```sh
player="$UNITY_EDITOR_DIR/PlaybackEngines/AndroidPlayer"
export JAVA_HOME="$player/OpenJDK" ANDROID_HOME="$player/SDK" UNITY_NDK_PATH="$player/NDK"
"$JAVA_HOME/bin/java" -classpath "$player/Tools/gradle/lib/gradle-launcher-9.3.1.jar" \
  org.gradle.launcher.GradleMain :launcher:assembleRelease
```

APK 输出到 `launcher/build/outputs/apk/release/`。本地测试包使用 Unity 默认调试签名。本地构建不代表已完成真机测试或云端提审。

## 工具兼容性

[Unity 6000.7](https://unity.com/releases/editor/beta/6000.7.0b6) 已移除 `libmain.so`，Java 层直接加载 `libunity.so` 和 `libil2cpp.so`。PICO CLI 1.0.0 本地 APK 校验仍要求旧库，会报告缺失；没有添加占位库。部分 SDK 依赖还有 16 KB 页对齐警告。项目检查与 APK 校验是两项不同的检查，云端兼容性仍需确认。
