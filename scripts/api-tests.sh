#!/usr/bin/env bash
# Führt die API-Tests in einer von vier Gruppen aus (CI: ein Job je Gruppe, damit ein Läufer mit 2 Kernen nicht überläuft).
# Gruppe 0 bis 2: Testklassen mit den Anfangsbuchstaben unten; Gruppe 3: alle übrigen, auch neue Anfangsbuchstaben.
# Vorher bauen: dotnet build AispaStudio.slnx -c Release. Weitere Argumente gehen an den Testlauf (z. B. --filter-method).
# Aufruf im Hauptordner: scripts/api-tests.sh 0|1|2|3 [Argumente]
set -euo pipefail

readonly CLASS_PREFIX='AispaStudio.Api.Tests.'
# 14.12.2026: zwei Gruppen reichten nicht mehr (Gruppe 1 nach 30 min abgebrochen). Jedes Einspielen der Beispieldaten kostet seit den
# Beispiel-Fällen rund eine halbe Minute mehr; die Klassen mit D spielen am häufigsten ein und stehen deshalb in Gruppe 1 mit wenig anderem.
# 18.12.2026: Gruppe 1 brach erneut nach 30 min ab (CI 24 min zuvor, Streuung bis +26 %); M (lokal 5 min) wandert nach Gruppe 0
# (CI 10 min), D allein braucht lokal 11 min.
# 18.12.2026, danach: vier Gruppen, je Gruppe in der CI deutlich unter 20 min (Schrittgrenze 30 min). Lokal je Buchstabe gemessen
# (Sekunden): A 71, B 60, C 96, D 667, E+F 135, G 67, H 90, I+J+K 107, L 163, M 300, N+O 74, P 70, Q+U+W 40, R 187, S 451,
# T 72, V 40; S und R laufen in der CI rund 1,5-mal so lange wie lokal.
readonly GROUP_ZERO_LETTERS='ABCHLM'
readonly GROUP_ONE_LETTERS='DEFG'
readonly GROUP_TWO_LETTERS='IJKS'

main() {
  local group="${1:-}"
  if [[ "${group}" != 0 && "${group}" != 1 && "${group}" != 2 && "${group}" != 3 ]]; then
    echo "Aufruf: scripts/api-tests.sh 0|1|2|3 [Argumente]" >&2
    exit 2
  fi
  shift

  local root
  root="$(cd "$(dirname "$0")/.." && pwd)"
  local option='--filter-class'
  local letters
  case "${group}" in
    0) letters="${GROUP_ZERO_LETTERS}" ;;
    1) letters="${GROUP_ONE_LETTERS}" ;;
    2) letters="${GROUP_TWO_LETTERS}" ;;
    3)
      option='--filter-not-class'
      letters="${GROUP_ZERO_LETTERS}${GROUP_ONE_LETTERS}${GROUP_TWO_LETTERS}"
      ;;
  esac

  local -a filters=()
  local letter
  for letter in $(echo "${letters}" | fold -w1); do
    filters+=("${option}" "${CLASS_PREFIX}${letter}*")
  done

  dotnet test --project "${root}/tests/AispaStudio.Api.Tests" -c Release --no-build -- "${filters[@]}" "$@"
}

main "$@"
