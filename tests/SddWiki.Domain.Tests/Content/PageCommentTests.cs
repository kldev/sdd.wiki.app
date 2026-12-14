using SddWiki.Domain.Content;

namespace SddWiki.Domain.Tests.Content;

public sealed class PageCommentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Page = Guid.NewGuid();
    private static readonly Guid Ann = Guid.NewGuid();
    private static readonly Guid Bob = Guid.NewGuid();

    [Fact]
    public void A_reply_to_a_reply_joins_the_same_thread()
    {
        var thread = PageComment.Write(Page, null, Ann, "  Is step 3 still right?  ", Now).Ok();
        var reply = PageComment.Write(Page, thread, Bob, "No, see the new runbook.", Now).Ok();
        var again = PageComment.Write(Page, reply, Ann, "Thanks", Now).Ok();

        Assert.True(thread.IsThread);
        Assert.Equal("Is step 3 still right?", thread.Body);
        Assert.Equal((thread.Id, thread.Id), (reply.ThreadId, again.ThreadId));
        Assert.Equal("comment.empty", PageComment.Write(Page, null, Ann, "   ", Now).Failure().Problems[0].Code);
        Assert.Equal("comment.too_long", PageComment.Write(Page, null, Ann, new string('x', 5001), Now).Failure().Problems[0].Code);
        Assert.Equal("comment.not_found", PageComment.Write(Guid.NewGuid(), thread, Ann, "elsewhere", Now).Failure().Problems[0].Code);
    }

    [Fact]
    public void Only_the_author_edits_and_the_author_or_an_admin_deletes()
    {
        var thread = PageComment.Write(Page, null, Ann, "First", Now).Ok();
        Assert.Equal("comment.not_author", thread.Edit(Bob, "Changed", Now).Failure().Problems[0].Code);
        thread.Edit(Ann, "First, fixed", Now.AddMinutes(1)).Ok();
        Assert.Equal(("First, fixed", Now.AddMinutes(1)), (thread.Body, thread.EditedAt));

        Assert.Equal("comment.not_author", thread.Delete(Bob, spaceAdmin: false, hasReplies: false, Now).Failure().Problems[0].Code);
        // with replies the thread stays as "deleted", so the replies keep their place
        Assert.False(thread.Delete(Bob, spaceAdmin: true, hasReplies: true, Now).Ok());
        Assert.True(thread.IsDeleted);
        Assert.Equal("", thread.Body);
        Assert.Equal("comment.not_found", thread.Edit(Ann, "Back", Now).Failure().Problems[0].Code);

        var reply = PageComment.Write(Page, thread, Bob, "Reply", Now).Ok();
        Assert.True(reply.Delete(Bob, spaceAdmin: false, hasReplies: false, Now).Ok());
    }

    [Fact]
    public void A_thread_is_resolved_by_its_author_or_an_editor_and_can_be_reopened()
    {
        var thread = PageComment.Write(Page, null, Ann, "Typo in the title", Now).Ok();
        var reply = PageComment.Write(Page, thread, Bob, "Fixed", Now).Ok();

        Assert.Equal("comment.not_thread", reply.SetResolved(true, Bob, true, Now).Failure().Problems[0].Code);
        Assert.Equal("comment.resolve_role", thread.SetResolved(true, Bob, canEditPage: false, Now).Failure().Problems[0].Code);
        thread.SetResolved(true, Bob, canEditPage: true, Now).Ok();
        thread.SetResolved(true, Ann, canEditPage: false, Now.AddHours(1)).Ok();
        Assert.Equal((Now, Bob), (thread.ResolvedAt, thread.ResolvedById)); // resolving again keeps the first
        thread.SetResolved(false, Ann, canEditPage: false, Now).Ok();
        Assert.False(thread.IsResolved);
    }

    [Fact]
    public void Mentions_are_logins_after_an_at_sign_but_not_e_mail_addresses()
    {
        var mentions = PageComment.Mentions("@pnair and @T.Silva, please check. Mail ops@example.com or @pnair again. (@sokafor)");
        Assert.Equal(["pnair", "t.silva", "sokafor"], mentions);
        Assert.Empty(PageComment.Mentions("No one here, just a@b.c and @-"));
    }
}
