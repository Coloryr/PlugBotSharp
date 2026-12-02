using System.Text.Json;
using System.Text.Json.Serialization;

namespace McPingPlugin.Ping;

/// <summary>
/// MOTD 的 JSON 转换：description 可能是字符串、对象，extra 里还可能是数字和字符串混着
/// </summary>
public sealed class MotdChatConverter : JsonConverter<MotdChat>
{
    /// <inheritdoc/>
    public override MotdChat? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        using var document = JsonDocument.ParseValue(ref reader);

        return FromElement(document.RootElement);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, MotdChat value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("text", value.Text);

        if (value.Bold is { } bold)
        {
            writer.WriteBoolean("bold", bold);
        }

        if (value.Italic is { } italic)
        {
            writer.WriteBoolean("italic", italic);
        }

        if (value.Underlined is { } underlined)
        {
            writer.WriteBoolean("underlined", underlined);
        }

        if (value.Strikethrough is { } strikethrough)
        {
            writer.WriteBoolean("strikethrough", strikethrough);
        }

        if (value.Obfuscated is { } obfuscated)
        {
            writer.WriteBoolean("obfuscated", obfuscated);
        }

        if (!string.IsNullOrEmpty(value.Color))
        {
            writer.WriteString("color", value.Color);
        }

        if (value.Extra is { Count: > 0 })
        {
            writer.WriteStartArray("extra");

            foreach (var child in value.Extra)
            {
                writer.WriteStartObject();
                writer.WriteString("text", child.Text);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    /// <summary>
    /// 把任意 JSON 值转成 chat 组件
    /// </summary>
    /// <param name="element">JSON 值</param>
    /// <returns>chat 组件</returns>
    public static MotdChat FromElement(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return MotdText.FromLegacy(element.GetString());
            case JsonValueKind.Number:
                return new MotdChat { Text = element.GetRawText() };
            case JsonValueKind.True:
                return new MotdChat { Text = "true" };
            case JsonValueKind.False:
                return new MotdChat { Text = "false" };
            case JsonValueKind.Array:
                return new MotdChat { Extra = [.. element.EnumerateArray().Select(FromElement)] };
            case JsonValueKind.Object:
                return FromObject(element);
            default:
                return new MotdChat();
        }
    }

    /// <summary>
    /// 对象形式的 chat 组件
    /// </summary>
    private static MotdChat FromObject(JsonElement element)
    {
        var chat = new MotdChat();

        if (element.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
        {
            chat.Text = text.GetString() ?? "";
        }
        else if (element.TryGetProperty("translate", out var translate) && translate.ValueKind == JsonValueKind.String)
        {
            // 少数服务端直接给 translate，没有 text，退化成显示 key
            chat.Text = translate.GetString() ?? "";
        }

        chat.Bold = ReadBool(element, "bold");
        chat.Italic = ReadBool(element, "italic");
        chat.Underlined = ReadBool(element, "underlined");
        chat.Strikethrough = ReadBool(element, "strikethrough");
        chat.Obfuscated = ReadBool(element, "obfuscated");

        if (element.TryGetProperty("color", out var color) && color.ValueKind == JsonValueKind.String)
        {
            chat.Color = color.GetString();
        }

        if (element.TryGetProperty("extra", out var extra))
        {
            chat.Extra = extra.ValueKind switch
            {
                JsonValueKind.Array => [.. extra.EnumerateArray().Select(FromElement)],
                JsonValueKind.String or JsonValueKind.Object => [FromElement(extra)],
                _ => []
            };
        }

        return chat;
    }

    /// <summary>
    /// 读一个可能写成 true / "true" 的开关
    /// </summary>
    private static bool? ReadBool(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => bool.TryParse(value.GetString(), out var parsed) ? parsed : null,
            _ => null
        };
    }
}

/// <summary>
/// 状态响应的 JSON 入口
/// </summary>
public static class MotdJson
{
    /// <summary>
    /// 解析用的选项
    /// </summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new MotdChatConverter() }
    };

    /// <summary>
    /// 解析 Java 版的状态响应
    /// </summary>
    /// <param name="json">响应 JSON</param>
    /// <returns>解析结果，失败返回 null</returns>
    public static ServerStatus? ParseStatus(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonSerializer.Deserialize<ServerStatus>(json, Options);
    }

    /// <summary>
    /// 解析一段独立的 MOTD JSON（字符串或对象都行）
    /// </summary>
    /// <param name="json">JSON 文本</param>
    /// <returns>chat 组件，失败返回 null</returns>
    public static MotdChat? ParseChat(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);

        return MotdChatConverter.FromElement(document.RootElement);
    }
}
