# OpenJLPT Data

## Source

Data sourced from [OpenJLPT](https://github.com/evanclan/OpenJLPT) by Evan Clan.

## License

**CC BY-SA 4.0** (Creative Commons Attribution-ShareAlike 4.0 International)

You are free to use, share, and adapt this data under the following terms:

- **Attribution**: You must give proper credit to OpenJLPT and its contributors.
- **ShareAlike**: If you remix or build upon this material, you must distribute your contributions under the same license.

## Data Contents

| Dataset | Files |
|---------|-------|
| Vocabulary | `vocab/n{1-5}.json` — 7,811 words across N5–N1 |
| Kanji | `kanji/n{1-5}.json` — 2,383 kanji characters across N5–N1 |
| Grammar | `grammar/n{1-5}.json` — 526 grammar points across N5–N1 |

## Upstream Sources

- **Tanos JLPT word lists** (Jonathan Waller) — CC BY
- **JMdict** — dictionary database
- **KANJIDIC2** — kanji dictionary
- **Tatoeba** — example sentences, CC BY 2.0 FR

See the upstream [NOTICE.md](https://github.com/evanclan/OpenJLPT/blob/main/NOTICE.md) for full attribution details.

## Updating

To update the data, re-download from the OpenJLPT repository:

```bash
for level in n1 n2 n3 n4 n5; do
  curl -sL "https://raw.githubusercontent.com/evanclan/OpenJLPT/main/data/json/vocab/$level.json" -o "vocab/$level.json"
  curl -sL "https://raw.githubusercontent.com/evanclan/OpenJLPT/main/data/json/kanji/$level.json" -o "kanji/$level.json"
  curl -sL "https://raw.githubusercontent.com/evanclan/OpenJLPT/main/data/json/grammar/$level.json" -o "grammar/$level.json"
done
```
