"""Transcribe lesson audio locally; generated drafts require human review."""

import argparse
import hashlib
import importlib.metadata
import json
import os
from pathlib import Path


def timestamp(seconds):
    milliseconds = round(seconds * 1000)
    minutes, milliseconds = divmod(milliseconds, 60000)
    seconds, milliseconds = divmod(milliseconds, 1000)
    return f"{minutes:02}:{seconds:02}.{milliseconds:03}"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", default="small")
    parser.add_argument("--download-only", action="store_true")
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    cache = root / "tmp/stt/models"
    os.environ.setdefault("HF_HOME", str(root / "tmp/stt/huggingface"))
    os.environ.setdefault("HF_HUB_DISABLE_SYMLINKS_WARNING", "1")
    from faster_whisper import WhisperModel, download_model

    model_path = download_model(args.model, cache_dir=str(cache), local_files_only=not args.download_only)
    if args.download_only:
        print(f"Model downloaded: {model_path}", flush=True)
        return
    model = WhisperModel(model_path, device="cpu", compute_type="int8", cpu_threads=4)
    source = root / "resource/JLPT-N5/listening"
    output = root / "resource/knowledge/JLPT-N5/lessons/transcripts/lesson-01"
    output.mkdir(parents=True, exist_ok=True)
    for index in range(1, 4):
        track = f"CD1.{index}"
        matches = list(source.rglob(f"{track}.mp3"))
        if len(matches) != 1:
            raise ValueError(f"Expected one audio for {track}, found {len(matches)}")
        audio = matches[0]
        print(f"Transcribing {track}", flush=True)
        segments, info = model.transcribe(
            str(audio), language="ja", task="transcribe", beam_size=5,
            vad_filter=True, condition_on_previous_text=False,
            word_timestamps=True,
        )
        records = []
        for segment in segments:
            record = {
                "id": f"n5-l01-cd1-{index}-s{len(records)+1:03}",
                "start_seconds": round(segment.start, 3),
                "end_seconds": round(segment.end, 3),
                "text": segment.text.strip(),
                "avg_logprob": segment.avg_logprob,
                "no_speech_prob": segment.no_speech_prob,
                "words": [{"start_seconds": round(w.start, 3), "end_seconds": round(w.end, 3),
                           "text": w.word, "probability": w.probability} for w in segment.words or []],
            }
            records.append(record)
            print(f"  {timestamp(segment.start)} - {timestamp(segment.end)}", flush=True)
        source_link = Path(os.path.relpath(audio, output)).as_posix()
        metadata = {
            "id": f"n5-l01-cd1-{index}", "level": "JLPT-N5", "lesson": 1,
            "track": track, "language": "ja", "status": "asr-draft-unreviewed",
            "human_verified": False, "rag_ready": False,
            "source_audio": source_link,
            "source_audio_sha256": hashlib.sha256(audio.read_bytes()).hexdigest(),
            "source_pdf_page": 22 if index == 1 else 23,
            "duration_seconds": info.duration,
            "engine": "faster-whisper", "engine_version": importlib.metadata.version("faster-whisper"),
            "model": args.model, "model_repository": f"Systran/faster-whisper-{args.model}",
            "model_revision": Path(model_path).name,
            "device": "cpu", "compute_type": "int8",
            "settings": {"language": "ja", "task": "transcribe", "beam_size": 5,
                         "vad_filter": True, "condition_on_previous_text": False,
                         "word_timestamps": True, "initial_prompt": None},
        }
        (output / f"{track.lower()}.json").write_text(
            json.dumps({"metadata": metadata, "segments": records}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        lines = ["---", *(f"{k}: {json.dumps(v, ensure_ascii=False)}" for k, v in metadata.items() if k != "settings"),
                 "---", "", f"# N5 - Bài 1 - {track}", "",
                 f"[Audio nguồn](<{source_link}>) | [Bài học](../../lesson-01.md) | [Dữ liệu đoạn và từ](./{track.lower()}.json)", "",
                 "> Bản nhận dạng tự động, chưa được người nghe kiểm duyệt. Chưa dùng làm nguồn RAG đã xác minh. Tên riêng và chữ kanji có thể nhận sai. Mốc thời gian là ước lượng của model.", "",
                 "## Transcript tiếng Nhật", "",
                 "Các đoạn dưới đây theo phân đoạn của model, chưa gán người nói hoặc số câu bài tập. Không dùng nội dung PDF làm prompt để tránh gợi sẵn đáp án.", "",
                 "| Mã đoạn | Bắt đầu | Kết thúc | Nội dung ASR |", "| --- | --- | --- | --- |"]
        for record in records:
            safe_text = record['text'].replace('|', '\\|').replace('\n', ' ')
            lines.append(f"| {record['id']} | {timestamp(record['start_seconds'])} | {timestamp(record['end_seconds'])} | {safe_text} |")
        lines += ["", "## Kiểm duyệt", "", "- Chưa đối chiếu bằng người nghe; chưa xác nhận tên riêng, đáp án hoặc phân vai.",
                  "- Chưa biên soạn bản dịch tiếng Việt. Không coi bản dịch suy luận là lời gốc.",
                  "- JSON giữ nguyên kết quả ASR, mốc thời gian từng từ và các chỉ số model; các chỉ số này không bảo đảm nội dung chính xác.", ""]
        (output / f"{track.lower()}.md").write_text("\n".join(lines), encoding="utf-8")
        print(f"Saved {track}: {len(records)} segments, {info.duration:.2f}s", flush=True)


if __name__ == "__main__":
    main()
