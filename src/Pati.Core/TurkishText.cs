using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Pati.Core;

/// <summary>Türkçe metni karşılaştırmaya hazırlar: "IŞIK", "ışık" ve "isik" aynı sonucu verir.</summary>
public static partial class TurkishText
{
    public static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormC))
        {
            var mapped = c switch
            {
                'ı' or 'I' or 'İ' or 'î' or 'Î' => 'i',
                'ş' or 'Ş' => 's',
                'ğ' or 'Ğ' => 'g',
                'ç' or 'Ç' => 'c',
                'ö' or 'Ö' => 'o',
                'ü' or 'Ü' or 'û' or 'Û' => 'u',
                'â' or 'Â' => 'a',
                _ => char.ToLowerInvariant(c),
            };
            if (char.IsLetterOrDigit(mapped)) result.Append(mapped);
            else if (mapped is not ('\'' or '’') && CharUnicodeInfo.GetUnicodeCategory(mapped) != UnicodeCategory.NonSpacingMark)
                result.Append(' ');
        }
        return Spaces().Replace(result.ToString(), " ").Trim();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
