# Đánh giá Model AI cho Dự án OmniDock (Cập nhật 27/11/2026)

> **Quy ước nguồn:** `[Độc lập]` = bên thứ ba đo; `[Hãng]` = hãng tự công bố; `[Thứ cấp]` = nguồn tổng hợp/báo chí. Ngày truy cập mọi nguồn web: **27/11/2026** (trừ `arena.ai` trả HTTP 403 khi truy cập trực tiếp).

## 1. Thông tin cơ bản & Bảng 1: Chỉ số Benchmark chính

*Định vị:* **Flagship** (`Gemini 4 Carbon`, `Gemini 4 Argon` [cũ], `Claude Opus 5.5`) · **Cân bằng** (`Gemini 4 Neon`, `Claude Sonnet 5.5`) · **Nhanh-rẻ** (`Gemini 4 Hydrogen`, `Claude Haiku 5.5`) · **Open-weight MoE 117B/5.1B active, Apache 2.0** (`GPT-OSS 120B`).
*Ngữ cảnh:* 7/8 model đạt **1M token** trên API (lưu ý `Gemini 4 Neon` trong app Antigravity giới hạn **512K** [12], Claude 5.5 max output **128K** [6][7]); riêng `GPT-OSS 120B` đạt **128K/131K** (131,072 token, cutoff 05/2024) [10][14].

| Model (bản đo chính) | Ra mắt | AA Intel [Độc lập] | AA Coding / Eng [Độc lập] | SWE-bench V / Pro / sweep | Terminal-Bench 4.1 (TB4.0) | GPQA Diamond [Độc lập] | HLE-Diamond / HLE | LMArena Text / WebDev | Tốc độ (tok/s) | Giá In/Out ($/1M) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Gemini 4 Neon** (`xhigh`) | 18/11/26 [1] | **61.5** [1] | CAI **58.6** / Eng **67.0** [1][15] | sweep **12.8%** / AG **39.0%** `[Hãng]` [16] | **65.2%** AA / **61.2%** TB [1][17] | **96.3%** [18] | **71.3%** HLE-D [1] | ~1512 `[Thứ cấp]` / ~1765 `[Thứ cấp]` [24] | **85** (`xhigh`) / **102** (`high`) [1] | **$3 / $15** (cache $0.15) [1][16] |
| **Gemini 4 Carbon** (`high`) | 28/10/26* [3] | **60.1** [2] | CAI **55.5** / Eng **65.4** [2][15] | — | **66.2%** AA / **64.5%** TB [2][17] | **96.5%** [19] | **69.1%** HLE-D [2] | ~1527 `[Thứ cấp]` / **1768** `[Hãng]` [3] | **51** (`high`) / **59** (`med`) [2] | **$4 / $20** (promo $2/$10 đến 30/11) [2][3] |
| **Gemini 4 Argon** (`high`) | 30/09/26* [4] | **50.5** [4] | CAI **45.5** / Eng **57.4** [4][15] | DeepSWE **77.9%** `[Hãng]` [22] | **58.1%** AA / **55.5%** TB [4][17] | **96.4%** [20] | **56.7%** HLE-D / **57.1%** HLE [4] | — / **1679.5** [20] | **79** (`high`) / **67** (`med`) [4] | **$4 / $20** (promo $2/$10 đến 30/11) [4][23] |
| **Gemini 4 Hydrogen** (`xhigh`) | 12/11/26 [5] | **54.1** [5] | CAI **52.3** / Eng **60.2** [5][15] | — | **55.1%** AA / **56.4%** (`high`) TB [5][17] | **96.8%** [21] | **58.8%** HLE-D [5] | — | **178** (`xhigh`) / **184** (`high`) [5] | **$1.50 / $7.50** (cache $0.075) [5] |
| **Claude Opus 5.5** (`max`) | 22/09/26 [6] | **59.1** [6] | CAI **58.2** / Eng **65.3** [6][15] | Pro **89.9%** `[Hãng/TC]` [25] | **59.1%** AA / **65.8%** TB (**66.4%** `[Hãng]`) [6][17][26] | **94.1%** (fb) / **90.6%** [27] | **67.9%** HLE-D / **61.4%** HLE (**67.7%** tools `[Hãng]`) [6][26] | ~1507 `[Thứ cấp]` / **1820.3** [27] | **117** (`max`) / **111** (`high`) [6] | **$4 / $20** (cache $0.20; Fast $8/$40) [6][26] |
| **Claude Sonnet 5.5** (`max`) | 28/09/26 [7] | **54.7** [7] | CAI **56.3** / Eng **58.6** [7][15] | Pro **81.3%** `[Hãng/TC]` [25] | **65.2%** AA / **63.9%** TB (**70.6%** `[Hãng]`) [7][17][28] | **95.6%** [29] | **53.3%** HLE-D / **55.0%** HLE (**64.5%** tools `[Hãng]`) [7][28] | — / **1786.3** (`1698.8`) [29] | **154** (`max`) / **142** (`high`) [7] | **$2 / $10** (cache $0.10) [7][28] |
| **Claude Haiku 5.5** (`max`) | 07/10/26 [8] | **36.5** [8] | CAI **29.6** / Eng **42.6** [8][15] | Pro **64.8%** `[Hãng/TC]` [25] | **33.3%** AA / **40.0%** TB (**39.2%** TB4.0) [8][17] | **89.6%** [30] | **29.6%** HLE-D / **44.4%** HLE (**57.4%** tools `[Hãng]`) [8] | — | **258** (`max`) / **231** (`high`) [8] | **$0.10 / $0.50** (>100K: $0.50/$2.50) [8][31] |
| **GPT-OSS 120B** (`high`) | 05/08/25 [10] | **3.8** [10] | Eng **11.2** (TB2.1 **26.2%**) [10] | Verified **26.0%** `[Độc lập]` / **62.4%** `[Hãng]` [14][32] | **0%** TB4.1 / **23.5%** TB-Hard [10] | **78.2%** AA / **75.8%** Epoch (**80.1%** `[Hãng]`) [10][14][33] | **3.8%** HLE-D / **19.6%** HLE [10] | ~1384 `[Thứ cấp]` / — | **200** (`high`) / **177** (`low`) [10] | **$0.15 / $0.60** (cache $0.10) [10] |

*Ghi chú ngày phát hành:* Carbon công bố 28/10 (Fairwind), mở API 10/11 [19], mở Antigravity AI Pro 23/11 [11]; Argon công bố 30/09 (Fairwind), GA 13/10 [13].
*Benchmark bổ sung (độc lập):* **Vals Index v2.2** (21/11/26) [34]: Sonnet 5.5 **69.45%**, Neon **69.23%** ($7.41/test), Carbon **68.83%** ($10.51), Opus 5.5 **68.70%** ($24.77). **Epoch Capabilities Index (ECI)** [18–21,27–30,33]: Carbon **170**, Opus 5.5 **169**, Hydrogen **167**, Argon **167**, Sonnet 5.5 **167**, Haiku 5.5 **160**, GPT-OSS 120B **140** (Neon chưa tính ECI). **Benchmark khác:** LiveCodeBench = `87.8%`, tau2-bench = `65.8%`, Aider Polyglot = `42%` (`44.4%` `[Hãng]`) chỉ có đủ cho `GPT-OSS 120B` [10][14][33]; 7 model mới hơn không có số trên Aider Polyglot (dừng cuối 2025) và `null` trên AA LiveCodeBench/tau2; BrowseComp chỉ thấy qua thứ cấp (Argon ~91.5%, Carbon/Hydrogen ~84.5–87.4%); METR không công bố số giờ horizon công khai cho Claude 5.5/Gemini 4 (chỉ đánh giá tiền phát hành Opus 5.5 "borderline above the bar" ở AI R&D).

## 2. Ảnh hưởng của mức Effort lên Điểm số & Lượng Token (Artificial Analysis v5.0.2) [1][2][4–10]

Dữ liệu trích xuất trực tiếp từ JSON đánh giá AA (27/11/2026); token/task = trung bình trọng số (`reasoning` + `answer`) mỗi tác vụ Intelligence Index; tổng output token là tổng cả bộ đánh giá:

| Model | Low (Intel / Token/task) | Medium (Intel / Token/task) | High (Intel / Token/task) | Xhigh (Intel / Token/task) | Max (Intel / Token/task) | Tổng Output (bộ AA) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Gemini 4 Neon** | 44.1 / 21.7K ($0.33) | 54.9 / 50.0K ($0.74) | **59.8** / 90.2K ($1.52) | **61.5** / 141.6K ($2.76) | — | **283M** (`xhigh`) |
| **Gemini 4 Carbon** | 54.2 / 86.2K ($2.83) | 58.4 / 103.0K ($2.64) | **60.1** / 122.8K ($3.00) | — | — | **205M** (`high`) |
| **Gemini 4 Argon** | — (chỉ đo med/high) | 47.7 / 100.4K ($3.37) | **50.5** / 116.4K ($2.57) | — | — | **113M** (`high`) |
| **Gemini 4 Hydrogen** | 26.9 / 14.1K ($0.14) | 41.1 / 39.4K ($0.32) | 51.0 / 85.0K ($0.79) | **54.1** / 154.4K ($1.24) | — | **304M** (`xhigh`) |
| **Claude Opus 5.5** | 34.8 / 19.1K ($0.42) | 48.3 / 43.8K ($1.02) | 51.8 / 60.1K ($1.50) | 57.5 / 103.4K ($2.12) | **59.1** / 173.3K ($3.00) | **218M** (`max`) |
| **Claude Sonnet 5.5** | 25.6 / 20.9K ($0.19) | 30.9 / 30.7K ($0.32) | 41.5 / 58.4K ($0.75) | 49.9 / 122.2K ($1.92) | **54.7** / 285.4K ($3.56) | **335M** (`max`) |
| **Claude Haiku 5.5** | 18.6 / 28.2K ($0.02) | 24.6 / 53.3K ($0.04) | 30.0 / 88.1K ($0.06) | 34.6 / 136.2K ($0.10) | **36.5** / 226.0K ($0.16) | **298M** (`max`) |
| **GPT-OSS 120B** | GPQA 67.1% / SWE 47.9% `[Hãng]` | GPQA 73.1% / SWE 52.6% `[Hãng]` | Intel **3.8** (GPQA 80.1% / SWE 62.4% `[Hãng]`) [14] | — | — | **72.4M** (`high`) |

*Nhận xét:* Tăng effort giúp cải thiện mạnh ở dòng nhỏ (`Hydrogen` +27.2 điểm từ `low`→`xhigh`, `Sonnet 5.5` +29.1 điểm `low`→`max`), nhưng chi phí/token tăng **7–19 lần** (`Sonnet 5.5 max` tốn tới 335M token — cao nhất bảng #94/94, đắt hơn cả `Opus 5.5 max` tính theo task AA). Với `Neon`, mức `high` đạt 59.8 điểm (97% mức `xhigh`) với chi phí và thời gian chỉ bằng ~55% `xhigh` [1].

## 3. Bảng 2: Điểm mạnh / Điểm yếu & Khuyến nghị theo 6 loại việc OmniDock

*Lưu ý tiếng Việt:* Không có benchmark độc lập chuẩn hóa cho tiếng Việt ở thế hệ 11/2026; nhận xét tiếng Việt dựa trên báo cáo kỹ thuật/thứ cấp và đặc điểm tokenizer.

| Model | Điểm mạnh chính (có số liệu) | Điểm yếu đã biết (có nguồn) | Phù hợp cho việc (1)–(6) |
| :--- | :--- | :--- | :--- |
| **Gemini 4 Neon** | #1 AA Coding Agent Index (**58.6**), #1 Intelligence (`xhigh` **61.5**), FrontierCode-AA 2.0 **44.4%**, AA-Omniscience hallucination thấp (**13.9–14.4%**), giá/hiệu năng tối ưu ($7.41/test Vals). | Cực dài dòng ở `xhigh` (**283M** token, TTFT **61.7s**); trong app Antigravity ngữ cảnh tối đa **512K** [12]; cộng đồng phản ánh lỗi rớt prompt-cache giữa phiên làm tốn quota [Thứ cấp]. | **Chủ lực (1) Code spec rõ (`high`), (3) Soát code/diff (`high`/`xhigh`), (4) Nghiên cứu web, (6) Kiến trúc** (nhanh hơn Carbon, rẻ hơn Opus). |
| **Gemini 4 Carbon** | ECI #3 (**170**), Terminal-Bench 4.1 **66.2%** AA / **64.5%** TB, an ninh mạng SOTA (SEC-bench Pro **88.2%**, CWE-bench **71%** `[Hãng]`), ít bịa (AA hallucination **11.4%** `high`, **4.2%** `med`), chống overreach/injection tốt [3]. | **Chậm nhất bảng** (**51 tok/s**, **39.8 phút/task** AA, TTFT **79.3s**); dễ "overthinking", kiểm tra lan man không cần thiết trên việc nhỏ `[Thứ cấp]`; đốt quota nhanh. | **Chủ lực (2) Code rủi ro cao (Win32, quản lý tiến trình, cô lập cửa sổ) & (6) Kiến trúc/thiết kế** ở mức `medium`/`high`. |
| **Gemini 4 Argon** | Từng là flagship 09/2026, AA-Omniscience hallucination cực thấp (**4.3%** `high`, Accuracy 48.3%) — hay từ chối thay vì bịa. | Giá $4/$20 nhưng điểm (50.5) thua cả `Hydrogen` và `Neon`; chậm (24.7 phút/task); **ngừng trên Antigravity từ 30/11/2026** [12]. | **Không chọn** (đã có Neon/Carbon thay thế và sắp bị gỡ). |
| **Gemini 4 Hydrogen** | Rất nhanh (**178–184 tok/s**), rẻ ($1.50/$7.50), AA Index **51.0** (`high`) / **54.1** (`xhigh`), GPQA **96.8%**, hallucination thấp (**8.5–8.7%**); có trên mọi gói Antigravity. | Ở `low`/`medium` suy luận agentic yếu (TB4.1 chỉ **6.6% / 28.3%**); ở `xhigh` lại sinh rất nhiều token (**304M** bộ AA, #93/94). | **Chủ lực (5) Việc khối lượng lớn đơn giản (`low`/`med`), và làm Executor trong Orchestrator cho (1)** ở mức `high`. |
| **Claude Opus 5.5** | CAI **58.2**, Terminal-Bench 4.1 **65.8%** (TB), SWE-bench Pro **89.9%** `[Hãng]`, WebDev **1820.3**; giỏi di chuyển/refactor mã lớn, văn phong tiếng Việt tự nhiên `[Thứ cấp]`. | TTFT cực lâu ở `max` (**340.4s**); AA-Omniscience hallucination **50.3%** (`max`)–**66.9%** (`med`) vì hay đoán khi không chắc [6]; **14.0% fallback** sang Opus 4.8 ở SWE-Atlas-QnA do bộ lọc an ninh mạng [15]; tốn quota riêng trên AI Pro. | **Phương án B cho (2) Code rủi ro cao, (3) Soát diff phức tạp, (6) Kiến trúc** (dùng `high`/`xhigh` thay vì `max` để tránh chờ lâu). |
| **Claude Sonnet 5.5** | Vals Index **69.45%** (#2), Code Migration **86.88%** [34], TB4.1 **65.2%** AA / **63.9%** TB, tốc độ **142–154 tok/s**, giá $2/$10. | Dài dòng nhất ở `max` (**335M** token, #94/94, **$3.56/task** AA); AA-Omniscience hallucination **43.3–63.6%** [7]; **10.5% fallback** trên SWE-Atlas-QnA [15]. | **Phù hợp (1) Code spec rõ / UI WPF & (3) Soát code** ở `medium`/`high` (tránh `max` để không phình token). |
| **Claude Haiku 5.5** | Nhanh nhất (**258 tok/s**), rẻ nhất ($0.10/$0.50 ≤100K), mạnh so với phân khúc nhỏ (GPQA **89.6%**). | Agentic/coding yếu (CAI **29.6**, TB4.1 **33.3%**); hallucination **34–40%**; **không có trong Antigravity** [12]. | **Chỉ dùng qua API cho (5) phân loại/tóm tắt khối lượng lớn** nếu dùng API ngoài. |
| **GPT-OSS 120B** | Mở (Apache 2.0), chạy được trên 1 GPU 80GB, nhanh (**200 tok/s**), rẻ ($0.15/$0.60). | Lạc hậu (cutoff **05/2024**, context 128K), AA Index **3.8**, TB4.1 **0%**, SWE-bench Verified độc lập **26.0%**, AA hallucination **86.9%** [10]; huấn luyện chủ yếu tiếng Anh [14]; **bị gỡ khỏi Antigravity 30/11/2026** [12]. | **Không dùng** cho dự án mới. |

## 4. Hạn mức Antigravity (Google AI Pro) & Lịch ngừng Model

* **Cơ chế tính quota [12][24][35]:** Antigravity tính theo **lượng công việc thực tế** (token xử lý, thinking tokens, đọc file, gọi tool, chạy build/test) chứ **không đếm số prompt**. Mức thinking càng cao (`High`, `Extra`/`xhigh`) càng tốn nhiều quota. Google **không công bố con số token/tín dụng cụ thể** cho từng gói.
* **Chu kỳ làm mới (Google AI Pro — $19.99/tháng, bản trả phí) [11][35]:** Có **2 lớp hạn mức**: quota làm mới theo cửa sổ **5 giờ**, nằm dưới một **trần tuần (weekly limit)**. Khi chạm trần tuần, chu kỳ 5 giờ tạm dừng cho tới khi reset tuần (cộng đồng ghi nhận tác vụ nặng có thể đốt 30–50% trần tuần trong 1 ngày [Thứ cấp]). Hỗ trợ bật **AI Credit Overages** (tính phí theo mức tiêu thụ Gemini Enterprise khi hết quota).
* **Tách pool & model nào tốn hơn [11][12][24]:**
  * **Thanh 1 — `Gemini Models` (pool dùng chung):** `Gemini 4 Neon`, `Gemini 4 Carbon`, `Gemini 4 Argon`, `Gemini 4 Hydrogen`. Hãng không công bố hệ số nhân giữa các model, nhưng theo lượng token tiêu thụ trên AA (`xhigh`/`high`), mức tiêu hao thực tế: **Carbon ≈ Neon (xhigh) > Argon > Neon (high) > Hydrogen**. Bản cập nhật cache ngày 23/11/2026 tăng ~**22%** khối lượng việc trên cùng quota [11].
  * **Thanh 2 — `Claude and GPT models` (pool riêng):** `Claude Opus 5.5`, `Claude Sonnet 5.5` (chỉ mở cho tài khoản AI Pro **trả phí, không phải bản trial** [12]), và `GPT-OSS 120B`.
  * **Tối ưu quota bằng `Orchestrator`:** Ghép planner (`Neon`/`Carbon`) + executor (`Hydrogen`); Google đo trên Terminal-Bench 4.0 cho thấy giảm **24% quota** và nhanh hơn **19%** so với chạy thẳng model lớn [5][12].
* **Lịch ngừng model ("Leaving Soon"):** **`Gemini 4 Argon`**, `Gemini 3.8 Flash`, `GPT-OSS-120b`, và `Claude 4.6` sẽ **bị gỡ khỏi Antigravity ngày 30/11/2026** [11][12].
* **`Gemini 4 Carbon` trong Antigravity:** Mở cho Google AI Pro (trước đó chỉ có ở AI Ultra $99.99) từ **23/11/2026** [11][12]; điểm mạnh hãng nhấn mạnh là suy luận dài nhiều bước/nhiều ngày, bảo mật SOTA, kháng prompt injection (0.0% ASR), và giữ đúng phạm vi [3].

## 5. Danh sách nguồn (truy cập 27/11/2026)

* [1] Artificial Analysis — `gemini-4-neon` & bài viết 18/11/2026: https://artificialanalysis.ai/models/gemini-4-neon · https://artificialanalysis.ai/articles/gemini-4-neon-intelligence-gain
* [2] Artificial Analysis — `gemini-4-carbon`: https://artificialanalysis.ai/models/gemini-4-carbon
* [3] Google Blog — Introducing Gemini 4 Carbon (28/10/2026): https://blog.google/innovation-and-ai/models-and-research/gemini-models/introducing-gemini-4-carbon/
* [4] Artificial Analysis — `gemini-4-argon` & Google Blog (30/09/2026): https://artificialanalysis.ai/models/gemini-4-argon · https://blog.google/innovation-and-ai/models-and-research/gemini-models/gemini-4-argon/
* [5] Artificial Analysis — `gemini-4-hydrogen` & Google Blog (12/11/2026, cập nhật 16/11): https://artificialanalysis.ai/models/gemini-4-hydrogen · https://blog.google/innovation-and-ai/models-and-research/gemini-models/introducing-gemini-4-hydrogen/
* [6] Artificial Analysis — `claude-opus-5-5`: https://artificialanalysis.ai/models/claude-opus-5-5
* [7] Artificial Analysis — `claude-sonnet-5-5`: https://artificialanalysis.ai/models/claude-sonnet-5-5
* [8] Artificial Analysis — `claude-haiku-5-5`: https://artificialanalysis.ai/models/claude-haiku-5-5
* [9] Epoch AI — `gemini-4-carbon` (ghi API 10/11/2026): https://epoch.ai/models/gemini-4-carbon
* [10] Artificial Analysis — `gpt-oss-120b`: https://artificialanalysis.ai/models/gpt-oss-120b
* [11] 9to5Google — Gemini 4 Carbon on AI Pro & quota reset (23/11/2026): https://9to5google.com/2026/11/23/antigravity-gemini-4-carbon/
* [12] Google Antigravity Docs — Choose a model (cập nhật 11/2026): https://antigravity.google/docs/models
* [13] Antigravity Blog — Gemini 4 Argon (13/10/2026): https://antigravity.google/blog/gemini-4-argon-in-google-antigravity/
* [14] OpenAI — Introducing gpt-oss & Model Card arXiv:2508.10925v1 (05/08/2025): https://openai.com/index/introducing-gpt-oss/ · https://arxiv.org/html/2508.10925v1
* [15] Artificial Analysis — Coding Agent Index v2.1: https://artificialanalysis.ai/agents/coding-agents
* [16] Google Blog — Introducing Gemini 4 Neon (18/11/2026, cập nhật 23/11): https://blog.google/innovation-and-ai/models-and-research/gemini-models/introducing-gemini-4-neon/
* [17] Terminal-Bench 4.1 Official Leaderboard: https://www.tbench.ai/
* [18] Epoch AI — `gemini-4-neon`: https://epoch.ai/models/gemini-4-neon
* [19] Epoch AI — `gemini-4-carbon`: https://epoch.ai/models/gemini-4-carbon
* [20] Epoch AI — `gemini-4-argon`: https://epoch.ai/models/gemini-4-argon
* [21] Epoch AI — `gemini-4-hydrogen`: https://epoch.ai/models/gemini-4-hydrogen
* [22] Google Blog — Gemini 4 Argon (DeepSWE): https://blog.google/innovation-and-ai/models-and-research/gemini-models/gemini-4-argon/
* [23] OrcaRouter — Gemini 4 Carbon AI Pro / giá promo: https://www.orcarouter.ai/blog/gemini-4-carbon-ai-pro-antigravity
* [24] Flavio Copes — Complete guide to Google Antigravity (25/11/2026): https://flaviocopes.com/antigravity/ · Arena (`403`): https://arena.ai/leaderboard/chat/text
* [25] Anthropic Docs / System Cards (qua search_web & trang Anthropic): https://www.anthropic.com/claude-sonnet-5-5-system-card · https://www-cdn.anthropic.com/fc1b44717c85dc068bc6ba5024219938094694bd/Claude%20Opus%205.5%20System%20Card.pdf
* [26] Anthropic — Introducing Claude Opus 5.5 (22/09/2026): https://www.anthropic.com/claude-opus-5-5
* [27] Epoch AI — `claude-opus-5-5`: https://epoch.ai/models/claude-opus-5-5
* [28] Anthropic — Introducing Claude Sonnet 5.5 (28/09/2026): https://www.anthropic.com/claude-sonnet-5-5
* [29] Epoch AI — `claude-sonnet-5-5`: https://epoch.ai/models/claude-sonnet-5-5
* [30] Epoch AI — `claude-haiku-5-5`: https://epoch.ai/models/claude-haiku-5-5
* [31] Anthropic — Claude Haiku 5.5 (07/10/2026): https://www.anthropic.com/claude/haiku
* [32] SWE-bench Official Leaderboard (`20250807_mini-v1.7.0_gpt-oss-120b`): https://www.swebench.com/
* [33] Epoch AI — `gpt-oss-120b`: https://epoch.ai/models/gpt-oss-120b
* [34] Vals AI — Model Comparison / Vals Index v2.2 (21/11/2026): https://www.vals.ai/comparison
* [35] Google Antigravity Docs — Plans & Quota (11/2026): https://antigravity.google/docs/plans
