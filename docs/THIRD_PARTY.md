# 第三方组件

| 组件 | 用途和来源 |
| --- | --- |
| [Tesseract OCR](https://github.com/tesseract-ocr/tesseract) 和 [Leptonica](https://github.com/DanBloomberg/leptonica) | 文字识别。原生运行库来自 [Tesseract 5.2.0 NuGet](https://www.nuget.org/packages/Tesseract/5.2.0)，见 [Apache 2.0](../ocr/LICENSE.txt) 和 [Leptonica 许可](../ocr/Leptonica-license.txt)。 |
| [tessdata_fast](https://github.com/tesseract-ocr/tessdata_fast) | 识别模型。Latin 与 rus 移除了可选词典以节省空间，见 [变更说明](../ocr/NOTICE.txt)。 |
| [franc](https://github.com/wooorm/franc) | 部分拉丁文字语言的特征数据，见 [MIT 许可](../ocr/franc-license.txt)。 |
| [OPUS-MT](https://github.com/Helsinki-NLP/Opus-MT) | 通过 [Argos Translate](https://github.com/argosopentech/argos-translate) 分发的中英双向 1.9 模型。原始模型作者 Jörg Tiedemann 和 Santhosh Thottingal，采用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。完整版的两个模型目录各有说明。 |
| [CTranslate2](https://github.com/OpenNMT/CTranslate2) 和 [SentencePiece](https://github.com/google/sentencepiece) | 本地推理和分词。见 [CTranslate2 许可](../packaging/CTranslate2-LICENSE.txt) 和 [SentencePiece 许可](../packaging/SentencePiece-LICENSE.txt)。 |
| [Python](https://www.python.org/) | 完整版内嵌 Python 3.11，许可文件位于安装目录的 `offline/python/LICENSE.txt`。 |
| [NSIS](https://nsis.sourceforge.io/) | Windows 安装包构建工具。 |

项目为个人自用，与上述项目或在线翻译服务提供方无隶属关系。
