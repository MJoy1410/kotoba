# Transcript nghe - N5 bài 1

## Bản chính đã chốt

Đã chốt các lựa chọn biên tập theo quyền quyết định người dùng giao. Các file `.context.*` là bản chính của knowledge base, gồm transcript phân vai, bản dịch tiếng Việt, mốc thời gian, đáp án và căn cứ biên tập.

| Track | Bản đọc chính | Dữ liệu chính | Đáp án bài tập |
| --- | --- | --- | --- |
| CD1.1 | [Markdown](cd1.1.context.md) | [JSON](cd1.1.context.json) | Ví dụ B; câu 1 A; câu 2 A |
| CD1.2 | [Markdown](cd1.2.context.md) | [JSON](cd1.2.context.json) | Ví dụ A; câu 1 A; câu 2 B |
| CD1.3 | [Markdown](cd1.3.context.md) | [JSON](cd1.3.context.json) | ① どうぞよろしく; ② はじめまして; ③ どうぞよろしく; ④ お仕事は; ⑤ 学生 |

Trạng thái bản chính: `status: editorial-final`, `canonical: true`, `editorial_accepted: true`, `rag_ready: true`. Đã chốt theo ASR, PDF và mạch hội thoại; `audio_verified: false` và `human_verified: false` vẫn được giữ vì chưa nghe kiểm chứng độc lập. Đây là chấp nhận bản biên tập làm tri thức, không phải xác nhận transcript nguyên văn bằng tai nghe.

Tổng 36 lượt/đoạn sau biên tập, gồm lời dẫn bài. Vai được suy ra theo hội thoại; bản dịch do AI biên soạn. Mức tin cậy cao/vừa là đánh giá biên tập, không phải xác suất đo được.

## Các quyết định đã chốt

| Vị trí | Quyết định | Căn cứ và giới hạn |
| --- | --- | --- |
| CD1.1 / lời dẫn | `例` | ASR レイ là từ dẫn ví dụ, phù hợp nhãn 例 trong PDF |
| CD1.1 / ví dụ | Người giới thiệu là `ますだ`; người hỏi lại nói `まつださんですね。` | PDF khoanh B = ますだ; mạch phủ nhận rồi nhắc lại tên cho thấy câu hỏi nhầm. Câu hỏi lại là khôi phục theo ngữ cảnh |
| CD1.1 / câu 1 | `さの` là tên đúng, `さろ` là tên bị hỏi nhầm; đáp án A | ASR có lời phủ nhận さろ và sửa thành さの |
| CD1.1 / câu 2 | Dùng kana `すずき`, đáp án A | ASR ghi 鈴木 ở hai lượt, người giới thiệu đồng ý ええ; không suy đoán kanji tên người |
| CD1.2 / trường đại học | `さくら大学`, `ふじ大学` | Dùng cách viết có trên hình thay vì kanji ASR tự chọn |
| CD1.2 / tên người | `こばやし`, `ごとう`, `はやし` | Dùng kana, không xác nhận kanji tên riêng từ ASR |
| CD1.2 / lời dẫn câu 2 | `2` thay cho `に。` | Vị trí trước hội thoại thứ hai phù hợp số thứ tự; không thêm số câu 1 vào lời dẫn khi ASR không ghi nhận |
| CD1.2 / câu 1 | Đáp án A - bác sĩ | Cả hai người đều nói là bác sĩ, không cần xác định giới tính |
| CD1.2 / tên công ty | `パワーでんき` | Chọn theo ASR パワーデンキ; hình PDF in パーワでんき được giữ nguyên ở mô tả nguồn |
| CD1.2 / câu 2 | Đáp án B | Chốt theo giả định biên tập はやし là người nữ được hỏi, làm tại Power Denki; ASR văn bản không xác định giới tính |
| CD1.3 | Tách 4 lượt X/Y, chốt 5 chỗ trống theo bảng trên | ASR khớp khung hội thoại PDF; câu hỏi/trả lời được tách theo thời gian từng từ |

Hai đáp án ví dụ được khoanh sẵn trong PDF. Các đáp án còn lại là đáp án biên tập từ ASR và ngữ cảnh, được ghi nguồn riêng trong JSON; không gắn nhãn đáp án chính thức của nhà xuất bản.

## ASR gốc để truy vết

Audio được xử lý cục bộ bằng `faster-whisper 1.2.1`, model đa ngôn ngữ `small`, CPU `int8`, ngôn ngữ `ja`. Các file gốc không thay đổi sau khi chốt bản biên tập.

| Track | Thời lượng | Số đoạn ASR | Văn bản gốc | Dữ liệu gốc |
| --- | --- | --- | --- | --- |
| CD1.1 | 34,584 giây | 11 | [Markdown](cd1.1.md) | [JSON](cd1.1.json) |
| CD1.2 | 73,656 giây | 18 | [Markdown](cd1.2.md) | [JSON](cd1.2.json) |
| CD1.3 | 18,792 giây | 3 | [Markdown](cd1.3.md) | [JSON](cd1.3.json) |

Tổng thời lượng: 127,032 giây; 32 đoạn ASR gốc. Bản gốc giữ `status: asr-draft-unreviewed`, `rag_ready: false`. JSON gốc có thời gian từng từ, cấu hình model, SHA-256 audio và chỉ số nhận dạng.

## Quy ước nhập RAG

- Chỉ nhập bản chính `.context.*` có `canonical: true` và `rag_ready: true`; chọn Markdown hoặc JSON làm đầu vào, tránh nhập cả hai gây trùng lặp.
- Không nhập ASR gốc, README hoặc nhật ký biên tập làm thêm bản transcript độc lập. Project chưa triển khai bộ nhập RAG; đây là quy ước dữ liệu cho bước triển khai sau.
- Khi chia chunk, giữ mã track, mã lượt, liên kết audio, thời gian và nguồn đáp án. Một nhóm hỏi-đáp nên giữ chung ngữ cảnh; tách lời dẫn khỏi nội dung hội thoại khi phù hợp.
- Phân biệt nguyên văn biên tập tiếng Nhật, bản dịch AI và đáp án. Với đáp án biên tập, giữ `provenance: context-inferred` thay vì đổi thành nguồn sách.
- Chấp nhận biên tập không thay đổi các cờ xác minh âm thanh. Khi trả lời câu hỏi cần nguyên văn chính xác tuyệt đối, nguồn audio và các ghi chú suy luận vẫn có thể được truy xuất.

[Về bài học](../../lesson-01.md) · [Hướng dẫn chạy lại ASR](../../../../../../scripts/README-transcription.md)
