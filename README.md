# 云海哨塔 / Skyrelay — Vibe Lab Android Export

这是《云海哨塔》用于 PICO Vibe Lab 云端构建的 Unity Android Gradle 导出工程。仓库根目录即导出的 Gradle 工程根目录；`unityLibrary/src/main/jniLibs/arm64-v8a/` 已包含本机预编译的 `libil2cpp.so`，云端构建不应重新触发 IL2CPP 编译。

- Unity: 6000.7.0f1
- Scripting Backend: IL2CPP
- ABI: arm64-v8a
- OpenXR: PICO XR Support / PICO controller profiles
- Vibe Lab prebuilt manifest: `.vibelab-prebuilt.json`

本机终验命令为 `:launcher:assembleRelease`；由于 Unity 标准导出工程不包含 `gradlew`，验证时使用 Unity 自带 Gradle/JDK 工具链。`local.properties`、APK、构建缓存和签名材料不应提交。
