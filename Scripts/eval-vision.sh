#!/usr/bin/env bash
# Synthetic inputs only. The helper receives no filenames or expected answers.
set -euo pipefail
cd "$(dirname "$0")/.."
helper=${1:?pass the patched helper followed by the model and projector paths}
model=${2:?expected model}
projector=${3:?expected projector}
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
render=convert
if command -v magick >/dev/null; then render=magick; fi
font=/usr/share/fonts/truetype/dejavu/DejaVuSans
i=0
for example in rising falling; do
    i=$((i+1))
    input=Evals/Vision/$example.png
    answer=$("$helper" --offline --no-warmup --log-disable -m "$model" --mmproj "$projector" \
        --image - -c 4096 -n 80 --temp 0 -p "$(cat Prompts/vision-v1.txt)" < "$input")
    printf '%s\n' "$answer"
    case "$example" in
        rising) trend=increasing ;;
        falling) trend=decreasing ;;
    esac
    # Never publish arbitrary model output. Changes in wording need review.
    if [[ "$answer" != "A line graph shows weekly traffic $trend from Monday to Friday." ]]; then
        echo "Output changed. Review the synthetic example before updating the GIF." >&2
        exit 1
    fi
    "$render" -size 1000x458 xc:'#0B3632' -font "$font-Bold.ttf" -pointsize 16 -fill '#9AE8C6' \
        -annotate +32+42 'DAYWEFT   /   LOCAL VISION TEST' -annotate +903+42 "0$i / 02" \
        -fill white -pointsize 34 -annotate +31+99 'Same labels, opposite trends' \
        -draw 'roundrectangle 32,132 493,424 14,14' \
        \( "$input" -resize 436x274 \) -gravity northwest -geometry +46+142 -composite \
        -font "$font-Bold.ttf" -fill '#9AE8C6' -pointsize 16 -annotate +533+179 'QWEN3-VL 2B   /   CPU' \
        -font "$font.ttf" -fill white -pointsize 25 \
        -annotate +533+235 "${answer%% "$trend"*}" \
        -font "$font-Bold.ttf" -pointsize 31 -fill '#ABF3CE' -annotate +533+280 "$trend" \
        -font "$font.ttf" -pointsize 25 -fill white -annotate +533+321 "${answer#*"$trend" }" \
        -fill '#ACCBC3' -pointsize 16 -annotate +533+396 'Synthetic chart    /    WSL inference' \
        -alpha off -strip "$tmp/$example.png"
done
"$render" -delay 360 "$tmp/rising.png" "$tmp/falling.png" +dither -colors 128 -layers Optimize -loop 0 docs/vision-charts.gif
