#!/bin/sh
set -eu
cd "$(dirname "$0")/.."

adb_bin="$(command -v adb 2>/dev/null || true)"
if [ -z "$adb_bin" ] && [ -x "$HOME/Library/Android/sdk/platform-tools/adb" ]; then
  adb_bin="$HOME/Library/Android/sdk/platform-tools/adb"
fi
if [ -z "$adb_bin" ]; then
  echo '未找到 adb；请安装 Android Platform Tools 或把它加入 PATH。' >&2
  exit 1
fi
if [ ! -s certs/skyrelay-ca.cer ]; then
  echo '缺少 certs/skyrelay-ca.cer，请先运行 npm run cert:https。' >&2
  exit 1
fi

if ! "$adb_bin" get-state >/dev/null 2>&1; then
  echo '未发现已授权的 PICO。请连接 USB、开启 USB 调试，并在头显里允许调试：' >&2
  "$adb_bin" devices >&2 || true
  exit 1
fi

"$adb_bin" shell mkdir -p /sdcard/Download >/dev/null
"$adb_bin" push certs/skyrelay-ca.cer /sdcard/Download/skyrelay-ca.cer >/dev/null
"$adb_bin" shell am start --activity-clear-top -a android.credentials.INSTALL >/dev/null

cat <<'MSG'
证书已复制到 PICO 的 Download 目录，并已打开系统证书安装器。
请在头显中完成手动确认：
1. 选择 Download/skyrelay-ca.cer。
2. 名称可填 Skyrelay Local CA。
3. 用途选择“VPN 和应用”或同类选项，然后确认。
4. 安装后重启 PICO 浏览器，再访问 HTTPS 地址。
MSG
