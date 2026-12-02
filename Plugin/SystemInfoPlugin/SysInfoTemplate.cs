using System.Globalization;
using System.Text.RegularExpressions;

namespace SystemInfoPlugin;

/// <summary>
/// 回复模板：把模板里的 {变量} 换成采集到的值，{变量:格式} 可以格式化数字
/// </summary>
public static partial class SysInfoTemplate
{
    /// <summary>
    /// {{ 和 }} 是转义，{name} 取值，{name:format} 带格式
    /// </summary>
    private static readonly Regex Token = new(@"\{\{|\}\}|\{([A-Za-z_][A-Za-z0-9_]*)(?::([^{}]*))?\}",
        RegexOptions.Compiled);

    /// <summary>
    /// 渲染模板。未知变量保持原样，方便在回复里发现写错的变量名
    /// </summary>
    /// <param name="template">模板</param>
    /// <param name="values">变量表</param>
    /// <returns>渲染后的文本</returns>
    public static string Render(string? template, IReadOnlyDictionary<string, object>? values)
    {
        if (string.IsNullOrEmpty(template))
        {
            return "";
        }

        if (values is null || values.Count == 0)
        {
            return Token.Replace(template, match => match.Value is "{{" or "}}" ? Escape(match.Value) : match.Value);
        }

        return Token.Replace(template, match => Replace(match, values));
    }

    /// <summary>
    /// 模板用到的变量名，按出现顺序去重
    /// </summary>
    /// <param name="template">模板</param>
    /// <returns>变量名</returns>
    public static List<string> Names(string? template)
    {
        var names = new List<string>();

        if (string.IsNullOrEmpty(template))
        {
            return names;
        }

        foreach (Match match in Token.Matches(template))
        {
            if (!match.Groups[1].Success)
            {
                continue;
            }

            var name = match.Groups[1].Value;

            if (!names.Contains(name))
            {
                names.Add(name);
            }
        }

        return names;
    }

    /// <summary>
    /// 替换一个 token
    /// </summary>
    private static string Replace(Match match, IReadOnlyDictionary<string, object> values)
    {
        if (!match.Groups[1].Success)
        {
            return Escape(match.Value);
        }

        var name = match.Groups[1].Value;

        if (!values.TryGetValue(name, out var value) || value is null)
        {
            return match.Value;
        }

        if (match.Groups[2].Success && match.Groups[2].Value.Length > 0 && value is IFormattable formattable)
        {
            try
            {
                return formattable.ToString(match.Groups[2].Value, CultureInfo.InvariantCulture) ?? "";
            }
            catch (FormatException)
            {
                // 格式串写错了就退回普通显示，不让一条模板拖垮整个回复
            }
        }

        return value switch
        {
            double number => number.ToString("0.##", CultureInfo.InvariantCulture),
            float number => number.ToString("0.##", CultureInfo.InvariantCulture),
            IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture) ?? "",
            _ => value.ToString() ?? ""
        };
    }

    /// <summary>
    /// 转义花括号
    /// </summary>
    private static string Escape(string token)
    {
        return token == "{{" ? "{" : "}";
    }
}
