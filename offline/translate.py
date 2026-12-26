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
    result = [[] for _ in lines]
    for idx, line in enumerate(lines):
        for chunk in re.split(r"(?<=[。！？])|(?<=[.!?])\s+",line):
            parts = tokenizer.encode(chunk.strip(), out_type=str)
            for i in range(0, len(parts), 150):
                batch.append(parts[i:i+150])
                owners.append(idx)
    for idx, item in zip(owners,model.translate_batch(batch, beam_size=2, max_batch_size=3, max_decoding_length=280, no_repeat_ngram_size=4)):
        result[idx].append("".join(item.hypotheses[0]).replace("▁"," ").strip())
    return [(" " if lang=="zh" else "").join(x) or s for x,s in zip(result,lines)]

print(json.dumps(translate(sys.argv[1], json.load(sys.stdin.buffer)),ensure_ascii=True))
