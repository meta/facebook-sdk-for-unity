#!/bin/bash
# Save the Facebook test user used for login automation (iOS and Android).
# Usage:
#   bash set_test_user.sh <email>                      # interactive: prompts for the password (hidden)
#   printf '%s' "$PW" | bash set_test_user.sh <email>  # non-interactive: password on stdin
# Writes the password to ~/.config/fb-unity-sdk-test/test_user_password (chmod 600) and the email + password-file
# path to config.env (created if missing). Use a Facebook *test user* of the app under test, never a personal account.
set -u
EMAIL="${1:-}"
[ -n "$EMAIL" ] || { echo "usage: $0 <test-user-email>" >&2; exit 2; }
case "$EMAIL" in
  *@tfbnw.net) ;;
  *) echo "warning: '$EMAIL' is not a @tfbnw.net test-user address. Use a Facebook test user, not a personal account." >&2 ;;
esac

DIR="$HOME/.config/fb-unity-sdk-test"; CFG="${FBTEST_CONFIG:-$DIR/config.env}"; PWF="$DIR/test_user_password"
mkdir -p "$DIR"; chmod 700 "$DIR"

if [ -t 0 ]; then read -r -s -p "Password for $EMAIL: " PW; echo >&2
else PW="$(cat)"; fi
PW="${PW%$'\n'}"
[ -n "$PW" ] || { echo "empty password" >&2; exit 1; }

( umask 077; printf '%s' "$PW" > "$PWF" ); chmod 600 "$PWF"
touch "$CFG"; chmod 600 "$CFG"
tmp="$(mktemp)"
grep -vE '^(FBTEST_TEST_USER_EMAIL|FBTEST_TEST_USER_PASSWORD_FILE)=' "$CFG" > "$tmp"
{ cat "$tmp"; echo "FBTEST_TEST_USER_EMAIL=\"$EMAIL\""; echo "FBTEST_TEST_USER_PASSWORD_FILE=\"$PWF\""; } > "$CFG"
rm -f "$tmp"
echo "saved test user $EMAIL (password -> $PWF, config -> $CFG)" >&2
