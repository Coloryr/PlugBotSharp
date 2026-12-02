using System.Text.Json.Nodes;
using PlugBotSharp.GitHubLib;

namespace PlugBotSharp.Tests;

/// <summary>
/// GitHub webhook 验签和事件解析
/// </summary>
public class GitHubTests
{
    [Fact]
    public void Signature_round_trips()
    {
        var signature = GitHubSignature.Sign("secret", "{\"hello\":1}");

        Assert.StartsWith("sha256=", signature);
        Assert.True(GitHubSignature.Verify("secret", "{\"hello\":1}", signature));
        Assert.False(GitHubSignature.Verify("secret", "{\"hello\":2}", signature));
        Assert.False(GitHubSignature.Verify("other", "{\"hello\":1}", signature));
        Assert.False(GitHubSignature.Verify("secret", "{\"hello\":1}", null));
    }

    [Fact]
    public void Push_event_is_parsed()
    {
        var payload = (JsonObject)JsonNode.Parse("""
            {
              "ref": "refs/heads/main",
              "repository": { "id": 1, "name": "repo", "full_name": "owner/repo", "html_url": "https://github.com/owner/repo" },
              "sender": { "login": "alice", "id": 2 }
            }
            """)!;

        var info = GitHubEvent.Parse("push", "delivery-1", payload);

        Assert.Equal("push", info.Event);
        Assert.Equal("delivery-1", info.Delivery);
        Assert.Equal("owner/repo", info.Repository!.FullName);
        Assert.Equal("alice", info.Sender!.Login);
        Assert.Equal(0, info.Number);
    }

    [Fact]
    public void Issue_comment_takes_the_number_from_issue()
    {
        var payload = (JsonObject)JsonNode.Parse("""
            {
              "action": "created",
              "issue": { "number": 42, "title": "Bug", "html_url": "https://github.com/owner/repo/issues/42" },
              "comment": { "id": 9, "body": "hi" },
              "repository": { "full_name": "owner/repo" },
              "sender": { "login": "bob" }
            }
            """)!;

        var info = GitHubEvent.Parse("issue_comment", "delivery-2", payload);

        Assert.Equal("created", info.Action);
        Assert.Equal(42, info.Number);
        Assert.Equal("bob", info.Sender!.Login);
    }

    [Fact]
    public void Pull_request_number_is_parsed()
    {
        var payload = (JsonObject)JsonNode.Parse("""
            {
              "action": "opened",
              "pull_request": { "number": 7, "title": "Feature" },
              "repository": { "full_name": "owner/repo" },
              "sender": { "login": "carol" }
            }
            """)!;

        var info = GitHubEvent.Parse("pull_request", "delivery-3", payload);

        Assert.Equal(7, info.Number);
        Assert.Equal("opened", info.Action);
    }

    [Fact]
    public void Repository_payload_is_parsed_by_the_source_generated_context()
    {
        var repo = System.Text.Json.JsonSerializer.Deserialize("""
            { "id": 1, "name": "repo", "full_name": "owner/repo", "private": true, "default_branch": "main" }
            """, GitHubJsonContext.Default.GitHubRepositoryObj)!;

        Assert.Equal("owner/repo", repo.FullName);
        Assert.True(repo.Private);
        Assert.Equal("main", repo.DefaultBranch);
    }
}
