#!/usr/bin/env python3
"""Serve web/ over HTTPS on the LAN so the PICO 4 browser can open it with WebXR enabled.

WebXR only works in a secure context. A plain http://192.168.x.x URL loads the page but the
browser hides the VR entry. This script creates a self-signed certificate (once, in .cert/) and
serves the demo on https://<LAN-IP>:8443. In the headset, accept the certificate warning once.

Usage: python3 tools/serve_https.py [port]
"""
import http.server
import socket
import ssl
import subprocess
import sys
from functools import partial
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
WEB = ROOT / "web"
CERT_DIR = ROOT / ".cert"
PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 8443


def is_private_lan(ip: str) -> bool:
    a, b = (int(x) for x in ip.split(".")[:2])
    # 198.18.0.0/15 is excluded on purpose: proxy/VPN TUN adapters use it and the headset can't reach it.
    return a == 10 or (a == 192 and b == 168) or (a == 172 and 16 <= b <= 31)


def lan_ips() -> list[str]:
    ips = []
    try:
        out = subprocess.run(["ifconfig"], capture_output=True, text=True).stdout
        ips = [line.split()[1] for line in out.splitlines() if line.strip().startswith("inet ")]
    except OSError:
        pass
    if not ips:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        try:
            s.connect(("10.255.255.255", 1))  # no packets are sent; this just picks the outbound interface
            ips = [s.getsockname()[0]]
        except OSError:
            pass
        finally:
            s.close()
    private = [ip for ip in ips if is_private_lan(ip)]
    return private or ["127.0.0.1"]


def ensure_cert(ips: list[str]) -> tuple[Path, Path]:
    cert, key = CERT_DIR / "cert.pem", CERT_DIR / "key.pem"
    marker = CERT_DIR / "ips.txt"
    tag = ",".join(ips)
    if cert.exists() and key.exists() and marker.exists() and marker.read_text() == tag:
        return cert, key
    CERT_DIR.mkdir(exist_ok=True)
    san = ",".join([f"IP:{ip}" for ip in ips] + ["IP:127.0.0.1", "DNS:localhost"])
    subprocess.run([
        "openssl", "req", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "365",
        "-keyout", str(key), "-out", str(cert), "-subj", "/CN=pico-dev",
        "-addext", f"subjectAltName={san}",
    ], check=True, capture_output=True)
    marker.write_text(tag)
    return cert, key


class NoCacheHandler(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        # Always serve the latest edit; the headset browser caches aggressively otherwise.
        self.send_header("Cache-Control", "no-store")
        super().end_headers()


def main() -> None:
    ips = lan_ips()
    cert, key = ensure_cert(ips)
    httpd = http.server.ThreadingHTTPServer(("0.0.0.0", PORT), partial(NoCacheHandler, directory=str(WEB)))
    ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    ctx.load_cert_chain(cert, key)
    httpd.socket = ctx.wrap_socket(httpd.socket, server_side=True)
    print(f"Serving {WEB}")
    print(f"  Mac:      https://localhost:{PORT}/")
    for ip in ips:
        print(f"  PICO 4:   https://{ip}:{PORT}/   (same Wi-Fi; accept the certificate warning once)")
    print("Ctrl+C to stop.")
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
