namespace TextRefine.Core.Conversion;

/// <summary>轉換模式：譯英、譯中、修飾美化。</summary>
public enum ConversionMode
{
    /// <summary>翻譯成英文。</summary>
    ToEnglish,

    /// <summary>翻譯成繁體中文。</summary>
    ToChinese,

    /// <summary>修飾美化（依原文語言，不改變語意）。</summary>
    Polish
}
