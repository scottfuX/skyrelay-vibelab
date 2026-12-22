# 云海哨塔 · Skyrelay

原生 Unity OpenXR 沙盘策略游戏。扳机选中蓝色哨塔，再选目标派遣一半驻军。双手握持调整沙盘。首次打开可完成或跳过基础练习，再进入风汐港，右上角可选择五章 22 张战役地图。

## 0.3.0 荆棘港试玩

完成或跳过基础练习后，打开「选关」，在航图最下一排选择「20 荆棘港」。红线会提前标出敌方集结路线。捏住可派兵的蓝塔或手牌时，战斗降到四分之一速度。暂停后最多预排四道指令，可逐条撤销。继续时按顺序执行，跳过已失效的指令。这些战斗规则仅在第 20 关生效。

## 工程

- `Native/`：Unity 6000.7.0f1 工程。Unity Hub 添加此目录，打开 `Assets/Scenes/SampleScene.unity` 并按 Play。首次打开需要获取锁定版本的 PICO XR SDK。
- 仓库根目录：为 Vibe Lab 预编译的 Android Gradle 导出。包名 `com.fuguangtao.skyrelay`，版本 `0.3.0`（版本号 16），ARM64，最低 API 29。资源与 IL2CPP 已编译，修改 Unity 源码后需要重新导出。不要把 SDK 路径、签名材料或 APK 提交到 Git。
- [WebXR 原版](https://github.com/scottfuX/skyrelay-vibelab/tree/archive/webxr-b2a7240)：保留网页版、巨人试炼和原始美术生成工具。原生版采用分章全景天空，尚未复刻全部动态环境和港口模拟。

## 本地打包

使用 Unity Hub 安装 Android Build Support、SDK、NDK 和 OpenJDK。macOS 下从仓库根目录执行：

```sh
player=/Applications/Unity/Hub/Editor/6000.7.0f1/PlaybackEngines/AndroidPlayer
export JAVA_HOME="$player/OpenJDK" ANDROID_HOME="$player/SDK" UNITY_NDK_PATH="$player/NDK"
"$JAVA_HOME/bin/java" -classpath "$player/Tools/gradle/lib/gradle-launcher-9.3.1.jar" \
  org.gradle.launcher.GradleMain :launcher:assembleRelease
```

APK 输出到 `launcher/build/outputs/apk/release/`。本地测试包使用 Unity 默认调试签名。本地构建不代表已完成真机测试或云端提审。

## 工具兼容性

[Unity 6000.7](https://unity.com/releases/editor/beta/6000.7.0b6) 已移除 `libmain.so`，Java 层直接加载 `libunity.so` 和 `libil2cpp.so`。PICO CLI 1.0.0 本地 APK 校验仍要求旧库，会报告缺失；没有添加占位库。部分 SDK 依赖还有 16 KB 页对齐警告。项目检查与 APK 校验是两项不同的检查，云端兼容性仍需确认。
