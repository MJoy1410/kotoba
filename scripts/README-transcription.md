# Chép lời audio N5 bài 1

Pipeline cục bộ dùng `faster-whisper`, Python 3.12, model đa ngôn ngữ `small`, CPU `int8`. Không gửi audio lên dịch vụ nhận dạng. Lần đầu cần mạng để tải thư viện từ PyPI và model `Systran/faster-whisper-small` từ Hugging Face.

Chạy từ thư mục gốc project, dùng Python 3.12 đã cài trên máy:

```powershell
$env:UV_CACHE_DIR = Join-Path (Get-Location) 'tmp/stt/uv-cache'
uv venv --python 3.12 tmp/stt/venv
uv pip install --python tmp/stt/venv/Scripts/python.exe -r scripts/requirements-transcription.txt
tmp/stt/venv/Scripts/python.exe scripts/transcribe_lesson.py --download-only --model small
tmp/stt/venv/Scripts/python.exe scripts/transcribe_lesson.py --model small
```

Môi trường Python, model và cache nằm trong `tmp/stt/`, được Git bỏ qua. Các phiên bản thư viện của lần chạy đầu được lưu trong `requirements-transcription.txt`.

Đầu vào là ba file `CD1.1.mp3`, `CD1.2.mp3`, `CD1.3.mp3` dưới `resource/JLPT-N5/listening/`. Script yêu cầu mỗi tên chỉ có đúng một file. Phạm vi hiện tại chỉ là N5 bài 1.

Đầu ra nằm trong `resource/knowledge/JLPT-N5/lessons/transcripts/lesson-01/`:

- Markdown để duyệt văn bản tiếng Nhật theo thời gian.
- JSON để xử lý dữ liệu: mã đoạn, thời gian từng đoạn/từ, SHA-256 audio, thông số nhận dạng và trạng thái kiểm duyệt.

Chạy lại sẽ ghi đè các file đầu ra cùng tên. Hãy lưu bản duyệt riêng trước khi chạy lại. Script giữ nguyên văn bản model trả về, không tự sửa tên riêng, phân vai, dịch hay điền đáp án theo PDF.

## Trước khi nhập RAG

Các bản sinh ra có `status: asr-draft-unreviewed`, `human_verified: false`, `rag_ready: false`. Bộ nhập dữ liệu nên lọc theo các cờ này; đây là metadata, chưa có bộ nhập RAG được triển khai trong project.

Cần nghe đối chiếu từng đoạn, kiểm tra tên riêng và các âm gần nhau, sửa đoạn bị thiếu/thừa, xác định phân vai và nhóm câu hỏi. Chỉ đánh dấu đã duyệt khi thực sự kiểm tra. Bản dịch và đáp án cần có nguồn/trạng thái riêng. Không coi chỉ số xác suất của model là xác nhận đúng nội dung.
