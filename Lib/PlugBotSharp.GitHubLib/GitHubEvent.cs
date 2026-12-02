using System.Text.Json;
using System.Text.Json.Nodes;

namespace PlugBotSharp.GitHubLib;

/// <summary>
/// webhook 报文转事件概要
/// </summary>
public static class GitHubEvent
{
    /// <summary>
    /// 解析 webhook
    /// </summary>
    /// <param name="eventName">X-GitHub-Event</param>
    /// <param name="delivery">X-GitHub-Delivery</param>
    /// <param name="payload">请求体</param>
    public static GitHubEventInfo Parse(string eventName, string delivery, JsonObject payload)
    {
        var repository = payload["repository"] is { } repo
            ? JsonSerializer.Deserialize(repo.ToJsonString(), GitHubJsonContext.Default.GitHubRepositoryObj)
            : null;

        var sender = payload["sender"] is { } user
            ? JsonSerializer.Deserialize(user.ToJsonString(), GitHubJsonContext.Default.GitHubUserObj)
            : null;

        return new GitHubEventInfo
        {
            Event = eventName,
            Delivery = delivery,
            Action = payload["action"]?.GetValue<string>() ?? "",
            Repository = repository,
            Sender = sender,
            Number = GetNumber(payload)
        };
    }

    /// <summary>
    /// issue / pull request 编号
    /// </summary>
    private static int GetNumber(JsonObject payload)
    {
        // issue_comment 的 number 在 issue 里
        if (payload["issue"]?["number"] is JsonNode issue && issue.GetValueKind() == JsonValueKind.Number)
        {
            return issue.GetValue<int>();
        }

        if (payload["pull_request"]?["number"] is JsonNode pull && pull.GetValueKind() == JsonValueKind.Number)
        {
            return pull.GetValue<int>();
        }

        if (payload["number"] is JsonNode number && number.GetValueKind() == JsonValueKind.Number)
        {
            return number.GetValue<int>();
        }

        return 0;
    }
}
