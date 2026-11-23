using Microsoft.EntityFrameworkCore;
using ServiceHub.Api.Common;
using ServiceHub.Api.Domain.Entities;
using ServiceHub.Api.Tests.Infrastructure;

namespace ServiceHub.Api.Tests;

/// <summary>AI drafts and suggestions with a fake provider: privacy, limits, access, parsing and failures.</summary>
[Collection(ApiCollection.Name)]
public class AiTests(ApiFactory factory)
{
    private FakeAiClient Ai => factory.Ai;

    /// <summary>Published business with one completed, reviewed booking whose comment contains a phone number.</summary>
    private async Task<(Infrastructure.Api Owner, Guid BusinessId, Guid ReviewId)> ReviewedBusinessAsync(string name)
    {
        var owner = await factory.RegisterAsync("এআই মালিক", TestData.NextPhone());
        var (businessId, serviceId, fieldId) = await TestData.CreatePublishedBusinessAsync(factory, owner, name);
        var customer = await factory.RegisterAsync("রহিম উদ্দিন", TestData.NextPhone());
        var time = await TestData.FirstFreeSlotAsync(customer, businessId, serviceId);
        var bookingId = (await customer.PostAsync("/api/bookings", TestData.BookingBody(serviceId, fieldId, time)).ExpectJson(201)).Id();
        await owner.PostAsync($"/api/businesses/{businessId}/bookings/{bookingId}/confirm").ExpectStatus(200);
        await factory.WithDbAsync(async db =>
        {
            var b = await db.Bookings.FirstAsync(x => x.Id == bookingId);
            b.StartAt = DateTime.UtcNow.AddHours(-3);
            b.EndAt = DateTime.UtcNow.AddHours(-2);
            await db.SaveChangesAsync();
        });
        await owner.PostAsync($"/api/businesses/{businessId}/bookings/{bookingId}/complete", new { }).ExpectStatus(200);
        await customer.PostAsync($"/api/me/bookings/{bookingId}/review",
            new { rating = 2, comment = "দেরিতে এসেছে। আমাকে ০১৭১১-২২৩৩৪৪ নম্বরে ফোন করুন, mail me at rahim@example.com" }).ExpectStatus(200);
        var reviewId = (await owner.GetJson($"/api/businesses/{businessId}/reviews"))["items"]![0].Id();
        return (owner, businessId, reviewId);
    }

    [Fact]
    public async Task Review_reply_draft_sends_no_contact_details_or_names_and_strips_them_from_the_draft()
    {
        var (owner, businessId, reviewId) = await ReviewedBusinessAsync("AI Review Shop");
        Ai.Reply = _ => "ধন্যবাদ। বিস্তারিত জানতে ০১৮১২৩৪৫৬৭৮ নম্বরে ফোন করুন বা www.example.com দেখুন।";

        var draft = await owner.PostAsync($"/api/businesses/{businessId}/reviews/{reviewId}/reply-draft").ExpectJson();

        var prompt = Ai.Prompts[^1];
        Assert.Contains("রেটিং: 2/5", prompt);
        Assert.DoesNotContain("০১৭১১", prompt);
        Assert.DoesNotContain("rahim@example.com", prompt);
        Assert.DoesNotContain("রহিম", prompt);
        Assert.False(ContactGuard.HasPhone(draft.Str("text")));
        Assert.DoesNotContain("www.example.com", draft.Str("text"));

        // Nothing is saved: the reply is still empty until the owner sends one.
        Assert.Null((await owner.GetJson($"/api/businesses/{businessId}/reviews"))["items"]![0]!["reply"]);
        await factory.WithDbAsync(async db =>
            Assert.True(await db.AiUsages.AnyAsync(u => u.BusinessId == businessId && u.Feature == "review_reply" && u.Succeeded)));
    }

    [Fact]
    public async Task Notice_and_service_drafts_parse_json_wrapped_in_prose()
    {
        var owner = await factory.RegisterAsync("এআই নোটিশ", TestData.NextPhone());
        var (businessId, _, _) = await TestData.CreateDraftBusinessAsync(owner, "AI Notice Shop");

        Ai.Reply = _ => "Here you go:\n```json\n{\"title\": \"ঈদের ছুটি।\", \"body\": \"ঈদ উপলক্ষে তিন দিন বন্ধ থাকবে। জরুরি হলে ০১৯১১২২৩৩৪৪।\"}\n```";
        var notice = await owner.PostAsync($"/api/businesses/{businessId}/ai/notice", new { hint = "ঈদে তিন দিন বন্ধ" }).ExpectJson();
        Assert.Equal("ঈদের ছুটি", notice.Str("title"));
        Assert.False(ContactGuard.HasPhone(notice.Str("body")));

        Ai.Reply = _ => "{\"shortDescription\": \"সব ব্র্যান্ডের এসির সার্ভিসিং\", \"description\": \"ফিল্টার পরিষ্কার, গ্যাস চেক।\"}";
        var service = await owner.PostAsync($"/api/businesses/{businessId}/ai/service", new { name = "AC servicing" }).ExpectJson();
        Assert.Equal("সব ব্র্যান্ডের এসির সার্ভিসিং", service.Str("shortDescription"));

        Ai.Reply = _ => "not json at all";
        await owner.PostAsync($"/api/businesses/{businessId}/ai/notice", new { hint = "অফার" }).ExpectStatus(502, "ai_failed");

        Ai.Reply = _ => "এসি সার্ভিসের নির্ভরযোগ্য দোকান।";
        var about = await owner.PostAsync($"/api/businesses/{businessId}/ai/about", new { }).ExpectJson();
        Assert.Contains("AC servicing", Ai.Prompts[^1]); // its own services are the facts the draft may use
        Assert.Equal("এসি সার্ভিসের নির্ভরযোগ্য দোকান।", about.Str("text"));
    }

    [Fact]
    public async Task Only_the_business_team_gets_business_drafts()
    {
        var owner = await factory.RegisterAsync("এআই মালিক২", TestData.NextPhone());
        var (businessId, _, _) = await TestData.CreateDraftBusinessAsync(owner, "AI Access Shop");
        var stranger = await factory.RegisterAsync("অপরিচিত", TestData.NextPhone());
        var moderator = await factory.RegisterAsync("এআই মডারেটর", TestData.NextPhone());
        await TestData.AssignRoleAsync(factory, moderator.UserId, "system_moderator");

        await stranger.PostAsync($"/api/businesses/{businessId}/ai/notice", new { hint = "অফার আছে" }).ExpectStatus(404);
        await moderator.PostAsync($"/api/businesses/{businessId}/ai/notice", new { hint = "অফার আছে" }).ExpectStatus(404);
        await factory.Anonymous().PostAsync($"/api/businesses/{businessId}/ai/notice", new { hint = "অফার আছে" }).ExpectStatus(401);
    }

    [Fact]
    public async Task Daily_limit_switched_off_and_provider_failure_are_reported_clearly()
    {
        var owner = await factory.RegisterAsync("এআই সীমা", TestData.NextPhone());
        var (businessId, _, _) = await TestData.CreateDraftBusinessAsync(owner, "AI Limit Shop");
        var body = new { hint = "নতুন সেবা চালু" };
        Ai.Reply = _ => "{\"title\": \"নতুন সেবা\", \"body\": \"চালু হয়েছে।\"}";

        try
        {
            Ai.Fail = true;
            await owner.PostAsync($"/api/businesses/{businessId}/ai/notice", body).ExpectStatus(502, "ai_failed");
            Ai.Fail = false;

            Ai.Enabled = false;
            Assert.False((await owner.GetJson("/api/ai/status"))["enabled"]!.GetValue<bool>());
            await owner.PostAsync($"/api/businesses/{businessId}/ai/notice", body).ExpectStatus(503, "ai_unavailable");
            Ai.Enabled = true;

            // The failed call counted; fill the rest of today's 30 for this business.
            await factory.WithDbAsync(async db =>
            {
                db.AiUsages.AddRange(Enumerable.Range(0, 29).Select(_ => new AiUsage
                    { UserId = owner.UserId, BusinessId = businessId, Feature = "write_notice", Succeeded = true, CreatedAt = DateTime.UtcNow }));
                await db.SaveChangesAsync();
            });
            await owner.PostAsync($"/api/businesses/{businessId}/ai/notice", body).ExpectStatus(429, "ai_limit");
        }
        finally
        {
            Ai.Fail = false;
            Ai.Enabled = true;
        }
    }

    [Fact]
    public async Task Moderator_gets_report_triage_and_a_text_only_verification_check()
    {
        var (owner, businessId, reviewId) = await ReviewedBusinessAsync("AI Moderation Shop");
        var reporter = await factory.RegisterAsync("রিপোর্টকারী", TestData.NextPhone());
        var report = await reporter.PostAsync("/api/reports", new
        {
            targetType = "business", targetBusinessId = businessId, reason = "fraud",
            description = "টাকা নিয়ে আর আসেনি। আমার নম্বর ০১৫৫৫১২৩৪৫৬",
        }).ExpectJson();
        var moderator = await factory.RegisterAsync("এআই মডারেটর২", TestData.NextPhone());
        await TestData.AssignRoleAsync(factory, moderator.UserId, "system_moderator");

        Ai.Reply = _ => "{\"urgency\": \"HIGH\", \"reason\": \"টাকা নেওয়ার অভিযোগ\", \"suggestedAction\": \"বুকিংয়ের ইতিহাস দেখুন\"}";
        var triage = await moderator.PostAsync($"/api/moderation/reports/{report.Id()}/triage").ExpectJson();
        Assert.Equal("high", triage.Str("urgency"));
        Assert.DoesNotContain("০১৫৫৫", Ai.Prompts[^1]);
        await owner.PostAsync($"/api/moderation/reports/{report.Id()}/triage").ExpectStatus(403);

        // A fresh draft with a phone and email in its submission.
        var other = await factory.RegisterAsync("এআই যাচাই", TestData.NextPhone());
        var (draftId, _, _) = await TestData.CreateDraftBusinessAsync(other, "AI Verify Shop");
        await other.PatchAsync($"/api/businesses/{draftId}", new { phone = "01911223344", email = "owner@example.com" }).ExpectJson();
        await TestData.SubmitVerificationAsync(other, draftId);
        var admin = await factory.AdminAsync();
        var requestId = (await admin.GetJson("/api/moderation/verifications?pageSize=100"))["items"]!.AsArray()
            .First(i => i!.Id("businessId") == draftId)!.Id();

        Ai.Reply = _ => "{\"summary\": \"বড় সমস্যা নেই\", \"flags\": [{\"severity\": \"low\", \"text\": \"ঠিকানা অস্পষ্ট\"}]}";
        var check = await moderator.PostAsync($"/api/moderation/verifications/{requestId}/check").ExpectJson();
        Assert.Equal("ঠিকানা অস্পষ্ট", check["flags"]![0].Str("text"));
        var prompt = Ai.Prompts[^1];
        Assert.Contains("AI Verify Shop", prompt);
        Assert.DoesNotContain("01911223344", prompt);
        Assert.DoesNotContain("owner@example.com", prompt);
        await other.PostAsync($"/api/moderation/verifications/{requestId}/check").ExpectStatus(403);
    }

    [Fact]
    public async Task Analytics_insight_uses_totals_and_is_cached()
    {
        var (owner, businessId, _) = await ReviewedBusinessAsync("AI Insight Shop");
        Ai.Reply = _ => "এই সময়ে ১টি বুকিং সম্পন্ন হয়েছে।";

        var first = await owner.GetJson($"/api/businesses/{businessId}/analytics/insight?days=30");
        var calls = Ai.Prompts.Count;
        Assert.Contains("বুকিং", Ai.Prompts[^1]);
        Assert.DoesNotContain("রহিম", Ai.Prompts[^1]);
        var second = await owner.GetJson($"/api/businesses/{businessId}/analytics/insight?days=30");
        Assert.Equal(first.Str("text"), second.Str("text"));
        Assert.Equal(calls, Ai.Prompts.Count);
    }
}
