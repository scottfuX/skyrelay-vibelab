# 云海哨塔 0.2.10 本机验证

2026-12-18，Unity 6000.7.0f1。以下都是实际 C# 战斗模型自动试玩或编辑器合成输入，不能推断真人胜率、阅读时间或双目操作手感。原始数据和日志在仓库根目录 build/tempo210。完整的三策略逐关表见该目录 campaign.md，多轮见 rounds.md。

## 为什么这样调

原来一整队抵达即进入固定 4 秒围攻，随后各路一起结算。驻军在路上和围攻期间都能补员。双子港蓝守样例中，20 人进攻 8 人，2.46 秒飞完，守方路上增 2、围攻再增 4。改后飞 3.78 秒，路上仍增 2，接触后只增 2，3.10 秒换旗。红守路上和围攻增兵分别从 1、4 变为 2、1。相邻援军、逐队盾塔抵消、铁壁、反打和合围窗口都保留。

试验固定第 2 图 0→3，双方互换。无 AI，按真实 Send、Tick、TowerImpact 和 CastCard 判断。普通 0 级塔 8 人起，产首兵及换旗采样步长 0.01 秒，最后一列从敌方发令开始，每 0.1 秒尝试由 36 人友塔 1 发援军或在被攻塔开铁壁，记录首轮结算仍守住的最晚发令时刻。它是这一局面的操作余量，不等于所有路线的最短反应时间。

|组|产速/普通/援军，旧值百分比|蓝/红补一兵秒|行军秒|接触至换旗秒|总秒|最晚援军/铁壁秒|主组竞技应对胜/负/超时|
|---|---|---|---:|---:|---:|---|---|
|base|100/100/100|1.00/1.25|2.46|4.00|6.46|4.4/6.4|429/73/2|
|a|70/75/75|1.43/1.79|3.28|4.00|7.28|4.6/7.2|427/74/3|
|b|70/75/75|1.43/1.79|3.28|2.60|5.88|3.2/5.8|415/89/0|
|c|60/55/55|1.67/2.09|4.47|2.60|7.07|3.4/7.0|403/91/10|
|d|62/60/60|1.62/2.02|4.10|3.00|7.10|3.8/7.1|401/91/12|
|e 节奏|68/65/90|1.48/1.84|3.78|3.10|6.88|4.7/6.8|407/97/0|
|final 加战役|68/65/90|1.48/1.84|3.78|3.10|6.88|4.7/6.8|381/123/0|

a 仍然等 4 秒。b、c、d 压缩了发援时间，c、d 还出现更多拖局。e 给敌军来袭预警多 1.32 秒，换旗前多 0.42 秒，援军也比旧版慢，但仍能多留 0.3 秒发令。中立 2.4→1.8 秒。风汐港敌首令单独从 3.8 延至 5.4 秒，让玩家先夺港，再根据预警救援。飞行速度按发令时的目标归属锁定基础值，预计抵达、清障和联攻共用航时。未改全局时间、5 秒派兵恢复、士气、战术目标时间、卡牌时长或倍率。可在 SkyrelayBalance 的 ProductionRate、MarchSpeed、ReliefSpeed、SiegeWindow、NeutralWindow 分别微调。旧自定义 JSON 若覆盖其他参数，结果可能不同。

## 战役梯度与例外

主组种子 101–124，保留组 24701–24724。每组按 23 图 × 24 牌序 × 3 策略运行 1,656 局，另有 1,344 条局部对照。每次使用原 BalanceTrials.Run 内的 Campaign，按 seed×100+map 发双方牌，蓝方沿用 0.2.9 Think、原估产策略、出兵和用牌间隔，无牌/应对/抢出分别统计，正式敌方自动决策。标准难度战术模式，每 0.2 秒推进，模型细分至 0.02 秒，180 秒截断。仅对已结束局求中位。地图几何、障碍、蓝方初始兵和抽牌顺序固定，开局敌方布防是战役试验变量。第 0 图风汐港单列，第 1 图无对手，三关快速教程另测。

|独立应对组|0.2.9 胜/负/超时 · 秒|0.2.10 胜/负/超时 · 秒|
|---|---|---|
|2–7|126/18/0 · 35.5|140/3/1 · 44.2|
|8–15|156/35/1 · 50.6|141/51/0 · 56.7|
|8–14 单列|156/11/1 · 58.9|141/27/0 · 59.6|
|16–22|144/24/0 · 45.0|92/76/0 · 77.0|
|2–22|426/77/1 · 44.0|373/130/1 · 58.5|

- 第 8 关起标准和强敌加重要点与及时补防，第 15 关保留目标专用开局。16 起最多三路合围、侧翼牵制、追击援军出发地，天火倾向配合攻城，急行重视剩余航程。未加快决策或出牌时钟，仍共用三张一次性牌。轻松档保留原策略。
- f/g 只加强部分驻军与决策时，后段仍有 120/168 胜。scan、formation 两轮探索发现 16、20、21 多方互耗，改用已有联军机制。14 号图敌方占据工坊 2，17 号图占据盾塔 4。有限开局兵调整见 Commanders.PrepareRivals，只修改实例。h 组第 7 关只有 6/24 胜、3 次超时，减轻守军后主组 22 胜，独立组 20 胜。第 19 关早期候选出现过轻松档压力测试超时，最终将各敌塔初始兵较原图减 2，保留工坊，主组和独立应对分别 10、9 胜。
- 梯度按段成立，单关有起伏。2–6 和 9 的应对策略仍全胜，13 比 14 难，独立组 21 比 22 难。第 15 关通用攻城策略两组应对均 0/24，旧版也是 0/24。原 Stress 专项每 3 秒向 2 号前哨发援，两次版本都可过 20 种敌牌组合，新版全部在 13.84 秒交付 24 人并解围。保留原 45 秒期限、36 人敌堡、首波 18 和解围断言，未把专项胜局替换进通用统计。若忽视目标仍容易失败。
- 23 图三策略共 3,312 局，主组 7、独立组 15 次超时。按原种子复跑至 480 秒，全部结束，最长 267.6 秒。应对只在独立组第 7 关种子 24707 超时，252.3 秒负。第 10 关不用牌在两组共超时 9 次。未发现永久僵局，仍有长尾。见 longi.csv 和 longcheck.csv。
- 局部 48 次含双方互换。主组 7 秒守住数普通/工坊/盾塔/晶塔为 4/4/28/17，先晶后工对比先工后晶全场平均净兵 24.29 对 21.21。征兵、铁壁、雷暴及时用牌守住数分别 42、48、34，无牌 8。急行、天火攻下 43、48，无牌 40。冰封阻断补防后 39，无牌 16。急行和雷暴使结算从 6.88 秒变为 5.00、9.88 秒。强双路压力下铁壁只守住 1/48，见 stress.csv 的 IronWallJoint。固定局面不代表整局单卡胜率。
- finalplay.log 记录编辑器合成捏合三关用时 35.94、35.20、24.64 秒，各 6 令，从首令起算。通过跳过、重开、败后重试、临时偏好键、恢复在途队伍、ETA 跨急行和雷暴过期、反打、合围、计时目标、441 次射线、手柄切换、追踪丢失与误触检查。原 8 图 × 3 难度随机压力 18 胜 6 负，最长 105.1 秒，150 秒超时 0。该入口牌序随机，独立于固定战役统计。Unity 退出码 0，全部断言结束后 UPM 在退出清理阶段报 write EPIPE，0.2.9 记录中也有同一现象。

## 改动与复跑

相对本机 0.2.9，Scripts 下 SkyrelayBalance、SkyrelayModel、Commanders、SkyrelayCards 调战斗与 AI。Editor 下 BalanceTrials 增加探针、样本量和解围记录，TrainingChecks 增加过期测试，TacticalChecks、SkyrelayPreview 按新航时取样并收紧铁壁断言。SkyrelayBuild、ProjectSettings/ProjectSettings.asset 改为 0.2.10 / 11。Tools/tempo.py 汇总，新旧说明在 README.md、TEMPO.md。未改存档键、输入、牌库资源、发布工程或 Vibe Lab。

在仓库根目录运行。旧版源快照为 build/tempo210/Scripts 和 Editor，pre.tar.gz 包含初始 13 项修改及 8 个未跟踪文件。要重测基线，在独立临时目录复制 Native 的 Assets、Packages、ProjectSettings，换用快照中的 Scripts 和 Editor，并复制新版 Editor/BalanceTrials.cs 作为探针入口。original.csv 与原 0.2.9 的 build/academy/final.csv 逐字节一致，base.csv 中原有样本也逐行一致。仅改 JSON 不能还原旧版 AI 和地图布防。

```sh
D=$(mktemp -d "$PWD/build/tempo-check.XXXXXX")
U=/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity
run_unity() {
  "$U" -batchmode -quit -buildTarget Android -projectPath "$PWD/Native" -executeMethod "Skyrelay.EditorTools.$1" -logFile "$D/$2.log"
}
export SIM_COUNT=24
SIM_OUTPUT="$D/final.csv" run_unity BalanceTrials.Run final
SIM_OUTPUT="$D/holdout.csv" SIM_SEED=24701 run_unity BalanceTrials.Run holdout
SIM_OUTPUT="$D/stress.csv" run_unity BalanceTrials.Stress stress
SKYRELAY_PREVIEW_OUTPUT="$D/Harbor.png" run_unity SkyrelayPreview.CaptureCommandLine preview
python3 Native/Tools/tempo.py build/tempo210/base.csv "$D/final.csv" build/tempo210/basecheck.csv "$D/holdout.csv"
python3 Native/Tools/trials.py "$D/final.csv" "$D/holdout.csv" "$D/stress.csv"
SKYRELAY_GRADLE_OUTPUT="$D/gradle" run_unity SkyrelayBuild.ExportAndroidGradleProjectCommandLine export
A=/Applications/Unity/Hub/Editor/6000.7.0f1/PlaybackEngines/AndroidPlayer
export JAVA_HOME="$A/OpenJDK" ANDROID_HOME="$A/SDK"
"$JAVA_HOME/bin/java" -cp "$A/Tools/gradle/lib/gradle-launcher-9.3.1.jar" org.gradle.launcher.GradleMain --offline --project-dir "$D/gradle" :launcher:assembleRelease
```

模拟时 SIM_CONFIG 接受 JSON 覆盖，SIM_SECONDS=480 可延长观察。每次输出同名 .csv.json 和 .csv.tempo。a–d 在未追加战役逻辑的版本试验，e 先分离增援，f 起调整战役。各组原始输出保存在本地目录，只有基线和最终版保留完整对应源码。

## 交付和设备

- build/tempo210/Skyrelay-0.2.10-release.apk 为本地 Android Release，com.fuguangtao.skyrelay，11，ARM64 IL2CPP，min 29 / target 36。Unity 导出成功，Gradle 9.3.1 离线 assembleRelease 155 个任务成功，存在 Gradle 10 弃用提示。使用与上版相同的本地 Android Debug 证书，apksigner v2 通过。SHA-256 为 `a6a978678c2fbb4d3f2ff823dddc3af1dd137c9f70b091739e12dd8da03c2c53`。旧 0.2.9 APK 的 SHA-256 仍为 `d24b86fa91cce9b34fc2635c7bb29e3d4e28a02cab47f5a3a002ad3ce6b891ab`。
- 指定 PICO Space Pro B3110（PB3110MGLB270135B）首次检查为唤醒状态，未操作。自然休眠、应用 STOPPED 且不可见后，pico-cli app install --replace 返回 Success。已核对 0.2.9（10）→ 0.2.10（11），appId、数据目录、签名与首次安装时间未变。安装后仍休眠，未卸载、清数据、强制唤醒或启动应用。原后台进程随替换结束。未检查用户存档内容、真人输入、真机启动或性能。证据见 device-idle.txt、device-install.json 和 device-after.txt。
