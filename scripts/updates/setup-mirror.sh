#!/bin/sh
# Run as root with the active nginx site as argument, in a folder containing the public key and mirror files.
set -eu
site=$(readlink -f "$1")
test -f "$site"
test -s release.pub
python3 -c 'import cryptography'
if ! id -u yokko-mirror >/dev/null 2>&1; then
    useradd --system --user-group --no-create-home --shell /usr/sbin/nologin yokko-mirror
fi
install -d -m 755 /usr/local/lib/yokko-neko
install -m 644 mirror.py release.pub /usr/local/lib/yokko-neko/
install -d -m 755 -o yokko-mirror -g yokko-mirror /var/lib/yokko-neko /var/lib/yokko-neko/windows
printf 'YOKKO Neko Windows mirror\n' > /var/lib/yokko-neko/windows/health.txt
install -m 644 yokko-mirror.service yokko-mirror.timer /etc/systemd/system/
install -m 644 yokko-mirror.conf /etc/nginx/snippets/
include='include /etc/nginx/snippets/yokko-mirror.conf;'
if ! grep -Fq "$include" "$site"; then
    test "$(grep -Ec '^[[:space:]]*server[[:space:]]*\{' "$site")" -eq 1
    backup=$(mktemp /var/backups/yokko-nginx.XXXXXX)
    cp -p "$site" "$backup"
    echo "Original site saved in $backup"
    sed -i "/^[[:space:]]*server[[:space:]]*{/a\    $include" "$site"
    if ! nginx -t || ! systemctl reload nginx; then
        cp -p "$backup" "$site"
        exit 1
    fi
else
    nginx -t
    systemctl reload nginx
fi
systemctl daemon-reload
systemctl enable --now yokko-mirror.timer
systemctl start yokko-mirror.service
