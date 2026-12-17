#!/usr/bin/env bash
# Build the README tour from the isolated app's own window renders.
set -euo pipefail
src=${1:?Expected a desktop-proof directory}
out=${2:?Expected an output GIF path}
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
render=convert
if command -v magick >/dev/null; then render=magick; fi
font=/usr/share/fonts/truetype/dejavu/DejaVuSans
heading=("Where did I" "leave off?")
if [[ ${3:-} == qwen ]]; then
    heading=("What does" "Qwen see?")
    titles=("Describe a build log" "Check a flight search" "Skip a private field")
    notes=("Compare the preset
OCR topic with Qwen’s
sentence below it." "The model describes
the visible details. It
can make mistakes." "A password label
stops this request
before Qwen runs.")
elif [[ ${3:-} == vision ]]; then
    heading=("How does" "vision work?")
    titles=("Start with pixels" "Read words locally" "Suggest a topic" "Block sensitive text" "Try another image" "Review in Save" "Search Memory")
    notes=("This image never says
‘GitHub Actions’. How
can we infer it?" "Tesseract reads text.
Yellow marks words
the rules matched." "GitHub and workflow
point to Actions. Did
the build pass? Unclear." "Adding ‘Password’
blocks this suggestion.
Filters can miss secrets." "Flight details suggest
trip planning. A booking
is still unknown." "Demo stays private.
Here we review a new
window in Save." "After restart we find
the approved label.
No image or transcript.")
else
    titles=("Choose what to save" "Search your memory" "Check the evidence" "Save a checkpoint" "Review a topic" "Pick up again" "Erase your history")
    notes=("Recording starts only
after you opt in." "Find editor activity near
a test file change." "Look for changes
in the Git revision." "Add a note and the
next thing to try." "Save the topic without
keeping the image." "Find your next step
after reopening." "Erasing activity also
clears the results.")

fi

# Delays are in hundredths of a second. Keep each UI state readable
# even in clients that show only the first frame.
frames=()
frame() {
    local name=$1 step=$2 delay=$3
    local input="$src/$name.png" file="$tmp/$name.png"
    [[ -s "$input" ]] || { echo "Missing test frame: $name" >&2; exit 1; }
    local args=(-size 960x741 xc:'#0B3632' -font "$font-Bold.ttf"
        -fill '#9AE8C6' -pointsize 14 -annotate +30+57 "DAYWEFT   /   WINDOWS"
        -fill white -pointsize 33 -annotate +28+134 "${heading[0]}" -annotate +28+174 "${heading[1]}")
    for i in "${!titles[@]}"; do
        local y=$((230 + 47*i)) ink='#A9C7BF'
        if (( i == step )); then
            args+=(-fill '#ABF3CE' -draw "roundrectangle 19,$((y-30)) 297,$((y+15)) 10,10")
            ink='#0B3632'
        fi
        args+=(-fill "$ink" -pointsize 14 -annotate "+33+$y" "0$((i+1))"
               -pointsize 17 -annotate "+70+$y" "${titles[i]}")
    done
    args+=(-font "$font.ttf" -pointsize 19 -fill white -annotate +30+593 "${4:-${notes[step]}}"
           -fill '#A9C7BF' -pointsize 15 -annotate +30+689 'Synthetic activity')
    "$render" "${args[@]}" \( "$input" -resize 624x701 -background '#F7F8F5' -gravity center -extent 624x701 \) \
        -gravity northwest -geometry +316+20 -composite -alpha off -strip "$file"
    frames+=(-delay "$delay" "$file")
}

if [[ ${3:-} == qwen ]]; then
    frame qwen-build    0 520
    frame qwen-flights  1 520
    frame qwen-blocked  2 440
elif [[ ${3:-} == vision ]]; then
    frame vision-input    0 310
    frame vision-matches  1 360
    frame vision-build    2 370
    frame vision-private  3 350
    frame vision-flights  4 325
    frame vision-vague    4 290 "These generic words
give too little evidence
to suggest a topic."
    frame topic           5 350
    frame vision-memory   6 380
else
    frame consent       0 280
    frame before-search 1  85
    frame editor        1  80
    frame memory        1 320
    frame projects      2 160
    frame revision      2 265
    frame checkpoint    3 265
    frame vision-input   4 240 "The demo starts with
a synthetic image."
    frame vision-matches 4 300 "Local OCR reads words.
Yellow marks the terms
the classifier matched."
    frame vision-build   4 300 "Dayweft infers a topic
from the matched words."
    frame topic          4 265
    frame resume        5 285
    frame erased        6 240
fi

"$render" "${frames[@]}" +dither -colors 128 -layers Optimize -loop 0 "$tmp/tour.gif"
count=$("$render" "$tmp/tour.gif" -format "." info: | wc -c)
expected=$(( ${#frames[@]} / 3 ))
[[ $count == "$expected" ]] || { echo "Expected $expected frames, got $count" >&2; exit 1; }
mv "$tmp/tour.gif" "$out"
