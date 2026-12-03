#!/usr/bin/env bash
set -euo pipefail

if [[ $# != 3 ]]; then
  echo "Kullanım: $0 API_ADRESI YETKILI_EMAIL DOSYA" >&2
  exit 1
fi
base=${1%/}
read -r -s -p "Personel şifresi: " password
printf '\n' >&2
payload=$(jq -n --arg email "$2" --arg password "$password" '{email:$email,password:$password}')
unset password
token=$(printf '%s' "$payload" | curl -fsS "$base/auth/login" -H 'Content-Type: application/json' --data-binary @- | jq -er .accessToken)
unset payload
printf 'Authorization: Bearer %s\n' "$token" | curl -fsS "$base/admin/images" -H @- -F "file=@$3"
printf '\n'
