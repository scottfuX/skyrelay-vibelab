#!/bin/sh
set -eu
cd "$(dirname "$0")/.."

ip="${1:-}"
if [ -z "$ip" ]; then
  ip="$(ipconfig getifaddr en0 2>/dev/null || true)"
fi
if [ -z "$ip" ]; then
  echo '未检测到 en0 局域网 IP；请执行：npm run cert:https -- <Mac局域网IP>' >&2
  exit 1
fi

host="$(scutil --get LocalHostName 2>/dev/null || true)"
mkdir -p certs
chmod 700 certs
umask 077

if [ ! -s certs/skyrelay-ca.key ] || [ ! -s certs/skyrelay-ca.crt ]; then
  openssl req -x509 -newkey rsa:2048 -nodes -sha256 \
    -keyout certs/skyrelay-ca.key \
    -out certs/skyrelay-ca.crt \
    -days 3650 \
    -subj '/CN=Skyrelay Local Development CA' \
    -addext 'basicConstraints=critical,CA:TRUE' \
    -addext 'keyUsage=critical,keyCertSign,cRLSign'
fi

openssl req -newkey rsa:2048 -nodes -sha256 \
  -keyout certs/skyrelay-server.key \
  -out certs/skyrelay-server.csr \
  -subj "/CN=$ip"

cat > certs/skyrelay-server.ext <<EXT
authorityKeyIdentifier=keyid,issuer
basicConstraints=critical,CA:FALSE
keyUsage=critical,digitalSignature,keyEncipherment
extendedKeyUsage=serverAuth
subjectAltName=@alt_names

[alt_names]
DNS.1=localhost
DNS.2=${host:-localhost}.local
IP.1=127.0.0.1
IP.2=$ip
EXT

openssl x509 -req -sha256 \
  -in certs/skyrelay-server.csr \
  -CA certs/skyrelay-ca.crt \
  -CAkey certs/skyrelay-ca.key \
  -CAcreateserial \
  -out certs/skyrelay-server.crt \
  -days 825 \
  -extfile certs/skyrelay-server.ext

openssl x509 -in certs/skyrelay-ca.crt -outform DER -out certs/skyrelay-ca.cer
chmod 600 certs/skyrelay-ca.key certs/skyrelay-server.key
chmod 644 certs/skyrelay-ca.crt certs/skyrelay-ca.cer certs/skyrelay-server.crt

echo "HTTPS 证书已生成，局域网地址：https://$ip:5176"
echo '请安装到头显的公开根证书：certs/skyrelay-ca.cer'
