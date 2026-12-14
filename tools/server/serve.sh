#!/bin/sh
cd /root/unity-work/www
exec python3 -m http.server 8099 --bind 0.0.0.0
