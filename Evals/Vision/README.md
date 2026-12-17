# Can Qwen distinguish opposite trends?

The two 800 × 496 grayscale PNGs use exactly the same title, day labels, grid and axes. The second reverses the data points. Each fresh helper receives only pixels on stdin and the same [v1 prompt](../../Prompts/vision-v1.txt). It sees neither the filename nor the expected answer. This isolates whether a change in the plotted line changes the summary.

| Synthetic input | Generated text | Wall time | Peak RSS |
| --- | --- | ---: | ---: |
| [Rising](rising.png) | A line graph shows weekly traffic increasing from Monday to Friday. | 7.60 s | 2.79 GiB |
| [Falling](falling.png) | A line graph shows weekly traffic decreasing from Monday to Friday. | 7.34 s | 2.79 GiB |

These were individual CPU runs on WSL2, AMD Ryzen 7 8745HX with 16 logical CPUs. Each time includes loading Qwen3-VL-2B-Instruct Q4_K_M and the Q8_0 projector in a new process. Filesystem caching may affect elapsed time. We used the Dayweft stdin patch with llama.cpp b13435 on Linux. The packaged Windows helper uses a different pinned build. This test goes straight to the model and omits the app's OCR checks, so it cannot predict end-to-end latency or whether the app will accept a given image.

With the helper, weights, Bash, ImageMagick and DejaVu Sans installed, run the following from the repository root to regenerate the [chart GIF](../../docs/vision-charts.gif).

```bash
./Scripts/eval-vision.sh /path/to/patched-helper /path/to/qwen.gguf /path/to/mmproj.gguf
```

The script stops if the wording changes so a human can review the new answer before publishing. Both charts are simple and high contrast. More complex axes, ambiguous screenshots and misleading text need separate evaluation.

## Other observations

The same helper described a synthetic build log in 10.54 s and a flight search in 6.44 s. It inferred a possible configuration or status from a list of workflow terms, and repeated Seattle and Boston despite the instruction to omit names. The prompt cannot serve as a privacy filter. Keep personal images out of this test and use only non-sensitive material for the optional Windows preview.
