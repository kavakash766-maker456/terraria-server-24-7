#!/usr/bin/env bash
set -e

PROVIDER="${TUNNEL_PROVIDER:-bore}"
echo "=========================================================="
echo "🌐 Starting FREE TCP Tunnel (Provider: $PROVIDER, Port: 7777)"
echo "=========================================================="

mkdir -p bin
rm -f /tmp/server_endpoint.txt

resolve_ipv4() {
    local host="$1"
    getent ahostsv4 "$host" 2>/dev/null | awk '{print $1; exit}' || echo "$host"
}

start_bore() {
    echo "⚡ Downloading bore v0.6.0 (Free, No API Key, No Account)..."
    curl -sSL -o /tmp/bore.tar.gz "https://github.com/ekzhang/bore/releases/download/v0.6.0/bore-v0.6.0-x86_64-unknown-linux-musl.tar.gz"
    tar -xzf /tmp/bore.tar.gz -C bin/
    rm -f /tmp/bore.tar.gz
    chmod +x bin/bore

    ./bin/bore local 7777 --to bore.pub > /tmp/bore.log 2>&1 &
    BORE_PID=$!

    for i in $(seq 1 15); do
        if grep -q "listening at bore.pub:" /tmp/bore.log 2>/dev/null; then
            ADDR=$(grep -oE "bore\.pub:[0-9]+" /tmp/bore.log | head -n 1)
            HOST="bore.pub"
            IPV4=$(resolve_ipv4 "$HOST")
            PORT=$(echo "$ADDR" | cut -d: -f2)
            echo "${HOST}|${IPV4}|${PORT}|bore.pub (Free Dynamic TCP)|${BORE_PID}" > /tmp/server_endpoint.txt
            return 0
        fi
        sleep 1
    done
    cat /tmp/bore.log || true
    return 1
}

start_pinggy() {
    echo "⚡ Starting Pinggy Asia-Pacific TCP Tunnel over SSH (Free, No API Key)..."
    ssh -o StrictHostKeyChecking=no -o ServerAliveInterval=30 -p 443 -R0:localhost:7777 tcp@ap.free.pinggy.io > /tmp/pinggy.log 2>&1 &
    PINGGY_PID=$!

    for i in $(seq 1 15); do
        if grep -qE "tcp://[a-zA-Z0-9.-]+:[0-9]+" /tmp/pinggy.log 2>/dev/null; then
            RAW=$(grep -oE "tcp://[a-zA-Z0-9.-]+:[0-9]+" /tmp/pinggy.log | head -n 1 | sed 's|tcp://||')
            HOST=$(echo "$RAW" | cut -d: -f1)
            IPV4=$(resolve_ipv4 "$HOST")
            PORT=$(echo "$RAW" | cut -d: -f2)
            echo "${HOST}|${IPV4}|${PORT}|pinggy.io Asia (Free TCP)|${PINGGY_PID}" > /tmp/server_endpoint.txt
            return 0
        fi
        sleep 1
    done
    cat /tmp/pinggy.log || true
    return 1
}

start_playit() {
    echo "⚡ Starting Playit.gg Official Agent (Free Static IP + Low-Lag Global Anycast)..."
    if [ -n "$PLAYIT_SECRET_KEY" ] && command -v docker >/dev/null 2>&1; then
        docker rm -f playit-agent >/dev/null 2>&1 || true
        docker pull -q ghcr.io/playit-cloud/playit-agent:1.0 >/dev/null 2>&1 || true
        docker run -d --name playit-agent --net=host -e SECRET_KEY="$PLAYIT_SECRET_KEY" ghcr.io/playit-cloud/playit-agent:1.0 >/dev/null
        for i in $(seq 1 25); do
            docker logs playit-agent > /tmp/playit.log 2>&1 || true
            if grep -qiE "tunnel|connected|tunnels loaded|ply\.gg|joinmc\.link|running" /tmp/playit.log 2>/dev/null; then
                break
            fi
            sleep 1
        done
        PLAYIT_PID=""
    else
        curl -sSL -o bin/playit "https://github.com/playit-cloud/playit-agent/releases/latest/download/playit-linux-amd64"
        chmod +x bin/playit
        export XDG_RUNTIME_DIR="/tmp"
        if [ -n "$PLAYIT_SECRET_KEY" ]; then
            export SECRET_KEY="$PLAYIT_SECRET_KEY"
            ./bin/playit --secret "$PLAYIT_SECRET_KEY" > /tmp/playit.log 2>&1 &
        else
            ./bin/playit > /tmp/playit.log 2>&1 &
        fi
        PLAYIT_PID=$!
        for i in $(seq 1 12); do
            if grep -qE "playit\.gg/claim/|tunnels loaded|[a-zA-Z0-9.-]+\.(ply\.gg|joinmc\.link):[0-9]+" /tmp/playit.log 2>/dev/null; then
                break
            fi
            sleep 1
        done
    fi

    echo "📋 Playit.gg log:"
    cat /tmp/playit.log | head -n 25 || true

    TUNNEL_ADDR=$(grep -oE "[a-zA-Z0-9.-]+\.(ply\.gg|joinmc\.link):[0-9]+" /tmp/playit.log | head -n 1 || true)
    if [ -n "$TUNNEL_ADDR" ]; then
        HOST=$(echo "$TUNNEL_ADDR" | cut -d: -f1)
        IPV4=$(resolve_ipv4 "$HOST")
        PORT=$(echo "$TUNNEL_ADDR" | cut -d: -f2)
        echo "${HOST}|${IPV4}|${PORT}|Playit.gg Static Tunnel (Low Lag)|${PLAYIT_PID}" > /tmp/server_endpoint.txt
        return 0
    fi

    if grep -qiE "connected|tunnels loaded|account_status" /tmp/playit.log 2>/dev/null; then
        echo "Playit.gg Dashboard|Use your Playit.gg Tunnel IP|See Playit.gg|Playit.gg Static Agent Connected|${PLAYIT_PID}" > /tmp/server_endpoint.txt
        return 0
    fi

    CLAIM=$(grep -oE "https://playit\.gg/claim/[a-zA-Z0-9_-]+" /tmp/playit.log | head -n 1 || echo "See Actions Logs")
    echo "playit.gg|Check Playit Dashboard|7777|Playit.gg Free Claim: $CLAIM|${PLAYIT_PID}" > /tmp/server_endpoint.txt
    return 0
}

if [ -n "$PLAYIT_SECRET_KEY" ] || [ "$PROVIDER" = "playit" ]; then
    start_playit || start_bore || start_pinggy
elif [ "$PROVIDER" = "pinggy" ]; then
    start_pinggy || start_bore
else
    start_bore || start_pinggy
fi

if [ -f /tmp/server_endpoint.txt ]; then
    IFS='|' read -r HOST IPV4 PORT LABEL TPID < /tmp/server_endpoint.txt
    echo "=========================================================="
    echo "🚀 TUNNEL CONNECTED!"
    echo "📡 Domain Host:   $HOST"
    echo "🔢 Numeric IPv4:  $IPV4"
    echo "🔌 Server Port:   $PORT"
    echo "🛡️ Provider:      $LABEL"
    echo "=========================================================="
else
    echo "❌ Failed to open any tunnel."
    exit 1
fi
