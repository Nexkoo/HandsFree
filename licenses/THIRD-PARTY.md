HandsFree uses Whisper (OpenAI), whisper.cpp (Georgi Gerganov), Whisper.net (Sandro Hanea), Silero VAD (Silero Team) and NAudio (Mark Heath) under the MIT license. The MIT terms in LICENSE apply to these components with their respective copyrights. The JFK benchmark comes from whisper.cpp/samples/jfk.wav.

.NET runtime and Visual C++ Redistributable are provided by Microsoft. See https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT and https://visualstudio.microsoft.com/license-terms/. Installer built with NSIS (https://nsis.sourceforge.io/License).

Sherpa-ONNX 1.13.8 (k2-fsa) is distributed under Apache-2.0. ONNX Runtime (Microsoft) is distributed under MIT. See LICENSE-sherpa-onnx.txt and LICENSE-onnxruntime.txt.

The interface embeds Source Sans 3 (Copyright 2010-2024 Adobe) and Literata (Copyright 2017 The Literata Project Authors), unchanged, under the SIL Open Font License 1.1. See LICENSE-source-sans.txt and LICENSE-literata.txt.

Optional Parakeet Ultra weights are derived from NVIDIA Parakeet TDT 0.6B v3, post-trained by Moondream, and exported and quantized to ONNX INT8 by leogaudin. HandsFree uses the four export files unchanged. Attribution and license [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

- [NVIDIA original](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3)
- [Moondream Parakeet Ultra](https://huggingface.co/moondream/parakeet-ultra)
- [ONNX conversion and checksums](https://huggingface.co/leogaudin/sherpa-onnx-nemo-parakeet-ultra-int8/tree/f7bc472677ff70be95cdb0ef9df509fee6f5ec0b)

transcribe.cpp 0.6.0 (The transcribe.cpp authors) is distributed under MIT and includes ggml (The ggml authors), miniz and Silero VAD. The notices are in `transcribe\licenses`. Catalog.json is derived from the model catalog of [Handy](https://github.com/cjpais/Handy) 0.10.3 (Copyright (c) 2025 CJ Pais, MIT), including its published error rates and speeds.

Catalog models are downloaded on demand from the [handy-computer](https://huggingface.co/handy-computer) GGUF conversions and are not redistributed with HandsFree. Each one keeps the license of its author, shown and linked on its card: CC BY 4.0 and CC BY-SA 4.0 (attribution to NVIDIA, Moondream and the other authors named on the model page), Apache 2.0, MIT, NVIDIA Open Model License, OpenMDW 1.1, FunASR Model License, Moonshine Community License and Health AI Developer Foundations.
