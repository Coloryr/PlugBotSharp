using System.Text.Json.Serialization;

namespace PlugBotSharp.GitHubLib;

/// <summary>
/// GitHub 用户
/// </summary>
public record GitHubUserObj
{
    [JsonPropertyName("login")]
    public string? Login { get; set; }
    [JsonPropertyName("id")]
    public long Id { get; set; }
    [JsonPropertyName("avatar_url")]
    public string? AvatarUrl { get; set; }
    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

/// <summary>
/// 仓库
/// </summary>
public record GitHubRepositoryObj
{
    [JsonPropertyName("id")]
    public long Id { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
    /// <summary>
    /// owner/repo
    /// </summary>
    [JsonPropertyName("full_name")]
    public string? FullName { get; set; }
    [JsonPropertyName("html_url")]
    public string? HtmlUrl { get; set; }
    [JsonPropertyName("description")]
    public string? Description { get; set; }
    [JsonPropertyName("private")]
    public bool Private { get; set; }
    [JsonPropertyName("default_branch")]
    public string? DefaultBranch { get; set; }
    [JsonPropertyName("owner")]
    public GitHubUserObj? Owner { get; set; }
}

/// <summary>
/// Issue
/// </summary>
public record GitHubIssueObj
{
    [JsonPropertyName("number")]
    public int Number { get; set; }
    [JsonPropertyName("title")]
    public string? Title { get; set; }
    [JsonPropertyName("body")]
    public string? Body { get; set; }
    [JsonPropertyName("state")]
    public string? State { get; set; }
    [JsonPropertyName("html_url")]
    public string? HtmlUrl { get; set; }
    [JsonPropertyName("user")]
    public GitHubUserObj? User { get; set; }
    [JsonPropertyName("pull_request")]
    public object? PullRequest { get; set; }
}

/// <summary>
/// Pull Request
/// </summary>
public record GitHubPullRequestObj
{
    [JsonPropertyName("number")]
    public int Number { get; set; }
    [JsonPropertyName("title")]
    public string? Title { get; set; }
    [JsonPropertyName("body")]
    public string? Body { get; set; }
    [JsonPropertyName("state")]
    public string? State { get; set; }
    [JsonPropertyName("html_url")]
    public string? HtmlUrl { get; set; }
    [JsonPropertyName("user")]
    public GitHubUserObj? User { get; set; }
    [JsonPropertyName("draft")]
    public bool Draft { get; set; }
    [JsonPropertyName("merged")]
    public bool Merged { get; set; }
}

/// <summary>
/// 评论
/// </summary>
public record GitHubCommentObj
{
    [JsonPropertyName("id")]
    public long Id { get; set; }
    [JsonPropertyName("body")]
    public string? Body { get; set; }
    [JsonPropertyName("html_url")]
    public string? HtmlUrl { get; set; }
    [JsonPropertyName("user")]
    public GitHubUserObj? User { get; set; }
}

/// <summary>
/// 解析出来的事件概要
/// </summary>
public record GitHubEventInfo
{
    /// <summary>
    /// 事件名，例如 push / issues / pull_request
    /// </summary>
    public string Event { get; init; } = "";
    /// <summary>
    /// action，例如 opened / closed / synchronize
    /// </summary>
    public string Action { get; init; } = "";
    /// <summary>
    /// 投递 id
    /// </summary>
    public string Delivery { get; init; } = "";
    /// <summary>
    /// 仓库
    /// </summary>
    public GitHubRepositoryObj? Repository { get; init; }
    /// <summary>
    /// 触发者
    /// </summary>
    public GitHubUserObj? Sender { get; init; }
    /// <summary>
    /// issue / pull request 编号，没有就是 0
    /// </summary>
    public int Number { get; init; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(GitHubUserObj))]
[JsonSerializable(typeof(GitHubRepositoryObj))]
[JsonSerializable(typeof(GitHubIssueObj))]
[JsonSerializable(typeof(GitHubPullRequestObj))]
[JsonSerializable(typeof(GitHubCommentObj))]
[JsonSerializable(typeof(object))]
public partial class GitHubJsonContext : JsonSerializerContext
{
}
