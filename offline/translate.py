import json, sys, pathlib, re
# The translator accepts lists of tokens. Load its native binding directly,
# without the optional model conversion tools, NumPy or BLAS.
sys.path.insert(0, str(pathlib.Path(sys.executable).parent / "ctranslate2"))
from _ext import Translator
import sentencepiece as sp

def translate(lang, lines):
    import os
    os.chdir(pathlib.Path(__file__).parent)
    folder = next(pathlib.Path(lang).glob("translate-*"))
    tokenizer = sp.SentencePieceProcessor(model_file=str(folder / "sentencepiece.model"))
    model = Translator(str(folder / "model"), device="cpu", compute_type="int8", intra_threads=2)
    batch, owners = [], []
    # An identical line has identical context in the offline line-based model.
    # Keep list markers out of the model. In particular, "10." alone can
    # translate as a quantity. Never treat "1.25" or a version as a marker.
    marker = re.compile(r"^(?:\d{1,5}\s*[.．](?=\s)|\d{1,5}[、)）]|\(\d{1,5}\)|（\d{1,5}）)\s*(?=\S)")
    prefixes, bodies = [], []
    for line in lines:
        match = marker.match(line)
        end = match.end() if match else 0
        prefixes.append(line[:end])
        bodies.append(line[end:])
    unique = list(dict.fromkeys(bodies))
    result = [[] for _ in unique]
    for idx, line in enumerate(unique):
        for chunk in re.split(r"(?<=[。！？])|(?<=[.!?])\s+",line):
            parts = tokenizer.encode(chunk.strip(), out_type=str)
            for i in range(0, len(parts), 150):
                batch.append(parts[i:i+150])
                owners.append(idx)
    # Bound peak working memory for long sentences while filling the CPU on short ones.
    longest = max(map(len, batch), default=1)
    batch_size = max(3, min(12, 450 // longest))
    output = model.translate_batch(batch, beam_size=2, max_batch_size=batch_size,
                                   max_decoding_length=280, no_repeat_ngram_size=4)
    for idx, item in zip(owners, output):
        result[idx].append("".join(item.hypotheses[0]).replace("▁"," ").strip())
    sep = " " if lang == "zh" else ""
    translated = {line: sep.join(parts) or line for line, parts in zip(unique, result)}
    return [prefix + translated[body] for prefix, body in zip(prefixes, bodies)]

print(json.dumps(translate(sys.argv[1], json.load(sys.stdin.buffer)),ensure_ascii=True))
