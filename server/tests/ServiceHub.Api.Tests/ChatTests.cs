using Microsoft.EntityFrameworkCore;
using ServiceHub.Api.Common;
using ServiceHub.Api.Domain.Entities;
using ServiceHub.Api.Tests.Infrastructure;

namespace ServiceHub.Api.Tests;

/// <summary>
/// The chat assistant with a fake provider: the model only routes, while businesses and bookings come from our database;
/// guests can search but not see bookings; business help needs membership; contact details never leave; limits hold.
/// </summary>
[Collection(ApiCollection.Name)]
public class ChatTests(ApiFactory factory)
{
    private FakeAiClient Ai => factory.Ai;

    private static object Ask(string text, Guid? businessId = null) =>
        new { messages = new[] { new { role = "user", content = text } }, businessId };

    [Fact]
    public async Task Guest_search_lists_real_published_businesses_and_sends_no_contact_details()
    {
        var owner = await factory.RegisterAsync("চ্যাট মালিক", TestData.NextPhone());
        var (businessId, _, _) = await TestData.CreatePublishedBusinessAsync(factory, owner, "Chat Cool AC");
        Ai.Reply = _ => "{\"intent\":\"search\",\"lang\":\"banglish\",\"reply\":\"Ei gulo pelam:\",\"search\":{\"categoryId\":5,\"area\":\"Mouchak\",\"homeService\":true}}";

        var guest = factory.Anonymous();
        Assert.True((await guest.GetJson("/api/ai/status"))["enabled"]!.GetValue<bool>());
        var res = await guest.PostAsync("/api/ai/chat", Ask("Mouchak e bari te AC thik korbe emon keu ache? amar number 01711-223344")).ExpectJson();

        Assert.Equal("search", res.Str("kind"));
        Assert.Equal("Ei gulo pelam:", res.Str("reply"));
        Assert.NotEmpty(res["businesses"]!.AsArray());
        Assert.All(res["businesses"]!.AsArray(), b =>
        {
            Assert.True(b!["isVerified"]!.GetValue<bool>());
            Assert.Equal(5, b["categoryId"]!.GetValue<int>());
        });
        Assert.Equal($"/search?categoryId=5&zoneId={Zones.Mouchak}&homeService=true", res.Str("searchUrl"));
        // The "see all" link runs the same search, which includes this business.
        var all = await guest.GetJson($"/api/public/businesses?categoryId=5&zoneId={Zones.Mouchak}&homeService=true&pageSize=100");
        Assert.Contains(all["items"]!.AsArray(), b => b!.Id() == businessId);
        Assert.DoesNotContain("01711", Ai.Prompts[^1]);

        // Guests are counted by a hash of their address, never by the address itself.
        await factory.WithDbAsync(async db =>
        {
            var usage = await db.AiUsages.OrderByDescending(u => u.Id).FirstAsync(u => u.Feature == "chat");
            Assert.Equal(Guid.Empty, usage.UserId);
            Assert.Equal(64, usage.ClientKey!.Length);
            Assert.True(usage.Succeeded);
        });
    }

    [Fact]
    public async Task Search_that_matches_nothing_drops_the_extra_wishes_and_says_so()
    {
        var owner = await factory.RegisterAsync("চ্যাট মালিক দুই", TestData.NextPhone());
        var (businessId, _, _) = await TestData.CreatePublishedBusinessAsync(factory, owner, "Chat Calm AC", Zones.Dhanmondi);
        Ai.Reply = _ => "{\"intent\":\"search\",\"lang\":\"en\",\"reply\":\"Here you go.\",\"search\":{\"categoryId\":5,\"area\":\"Dhanmondi\",\"emergency\":true,\"minRating\":5}}";

        var res = await factory.Anonymous().PostAsync("/api/ai/chat", Ask("Emergency AC repair in Dhanmondi, 5 stars only")).ExpectJson();

        Assert.Equal("Nothing matched every filter, so here are businesses for that service and area.", res.Str("reply"));
        Assert.NotEmpty(res["businesses"]!.AsArray());
        Assert.Equal($"/search?categoryId=5&zoneId={Zones.Dhanmondi}", res.Str("searchUrl"));
        var all = await factory.Anonymous().GetJson($"/api/public/businesses?categoryId=5&zoneId={Zones.Dhanmondi}&pageSize=100");
        Assert.Contains(all["items"]!.AsArray(), b => b!.Id() == businessId);
    }

    [Fact]
    public async Task My_bookings_needs_a_login_and_lists_only_the_users_own_bookings_without_sending_them()
    {
        var owner = await factory.RegisterAsync("চ্যাট বুকিং মালিক", TestData.NextPhone());
        var (businessId, serviceId, fieldId) = await TestData.CreatePublishedBusinessAsync(factory, owner, "Chat Booking AC");
        var customer = await factory.RegisterAsync("চ্যাট গ্রাহক", TestData.NextPhone());
        var other = await factory.RegisterAsync("অন্য গ্রাহক", TestData.NextPhone());
        var mine = await customer.PostAsync("/api/bookings",
            TestData.BookingBody(serviceId, fieldId, await TestData.FirstFreeSlotAsync(customer, businessId, serviceId))).ExpectJson(201);
        var theirs = await other.PostAsync("/api/bookings",
            TestData.BookingBody(serviceId, fieldId, await TestData.FirstFreeSlotAsync(other, businessId, serviceId, skip: 2))).ExpectJson(201);
        Ai.Reply = _ => "{\"intent\":\"my_bookings\",\"lang\":\"bn\",\"reply\":\"দেখছি।\"}";

        var guest = await factory.Anonymous().PostAsync("/api/ai/chat", Ask("আমার বুকিংয়ের কী অবস্থা?")).ExpectJson();
        Assert.Equal("link", guest.Str("kind"));
        Assert.Equal("/login", guest.Str("linkUrl"));
        Assert.Null(guest["bookings"]);

        var res = await customer.PostAsync("/api/ai/chat", Ask("আমার বুকিংয়ের কী অবস্থা?")).ExpectJson();
        Assert.Equal("bookings", res.Str("kind"));
        var numbers = res["bookings"]!.AsArray().Select(b => b!.Str("number")).ToList();
        Assert.Contains(mine.Str("bookingNumber"), numbers);
        Assert.DoesNotContain(theirs.Str("bookingNumber"), numbers);
        Assert.Equal("pending", res["bookings"]![0]!.Str("status"));
        Assert.DoesNotContain(mine.Str("bookingNumber"), Ai.Prompts[^1]);
    }

    [Fact]
    public async Task Owner_gets_a_notice_draft_in_chat_but_a_stranger_naming_the_business_does_not()
    {
        var owner = await factory.RegisterAsync("চ্যাট নোটিশ মালিক", TestData.NextPhone());
        var (businessId, _, _) = await TestData.CreateDraftBusinessAsync(owner, "Chat Notice Shop");
        const string ask = "ekta notice likhe dao: Eid e shob service e 10% chhar";
        Ai.Reply = p => p == ask
            ? "{\"intent\":\"notice\",\"lang\":\"banglish\",\"reply\":\"Thik ache.\",\"notice\":{\"hint\":\"ঈদে সব সেবায় ১০% ছাড়\"}}"
            : "{\"title\": \"ঈদে ১০% ছাড়\", \"body\": \"ঈদ উপলক্ষে সব সেবায় ১০% ছাড়।\"}";

        var res = await owner.PostAsync("/api/ai/chat", Ask(ask, businessId)).ExpectJson();
        Assert.Equal("notice", res.Str("kind"));
        Assert.Equal("ঈদে ১০% ছাড়", res["notice"]!.Str("title"));
        Assert.Equal($"/w/{businessId}/page/notices", res.Str("linkUrl"));
        Assert.Contains("ঈদে সব সেবায় ১০% ছাড়", Ai.Prompts[^1]);

        var stranger = await factory.RegisterAsync("অপরিচিত", TestData.NextPhone());
        var before = Ai.Prompts.Count;
        var refused = await stranger.PostAsync("/api/ai/chat", Ask(ask, businessId)).ExpectJson();
        Assert.Equal("help", refused.Str("kind"));
        Assert.Null(refused["notice"]);
        Assert.Equal(before + 1, Ai.Prompts.Count); // only the routing call; no notice was drafted
    }

    [Fact]
    public async Task Help_answers_have_contact_details_removed_and_plain_text_is_kept()
    {
        var user = await factory.RegisterAsync("চ্যাট প্রশ্ন", TestData.NextPhone());
        Ai.Reply = _ => "{\"intent\":\"help\",\"lang\":\"en\",\"reply\":\"Press Change time in My bookings, or call 01812345678.\"}";
        var res = await user.PostAsync("/api/ai/chat", Ask("How do I reschedule?")).ExpectJson();
        Assert.Equal("help", res.Str("kind"));
        Assert.StartsWith("Press Change time in My bookings", res.Str("reply"));
        Assert.False(ContactGuard.HasPhone(res.Str("reply")));

        Ai.Reply = _ => "Sorry, I can only help with ServiceHub BD.";
        var plain = await user.PostAsync("/api/ai/chat", Ask("Who won the match?")).ExpectJson();
        Assert.Equal("Sorry, I can only help with ServiceHub BD.", plain.Str("reply"));
    }

    [Fact]
    public async Task Daily_chat_limit_and_switched_off_ai_are_reported_clearly()
    {
        var user = await factory.RegisterAsync("চ্যাট সীমা", TestData.NextPhone());
        Ai.Reply = _ => "{\"intent\":\"help\",\"lang\":\"bn\",\"reply\":\"ঠিক আছে।\"}";
        try
        {
            Ai.Enabled = false;
            await user.PostAsync("/api/ai/chat", Ask("হ্যালো")).ExpectStatus(503, "ai_unavailable");
            Ai.Enabled = true;

            await factory.WithDbAsync(async db =>
            {
                db.AiUsages.AddRange(Enumerable.Range(0, 20).Select(_ => new AiUsage
                    { UserId = user.UserId, Feature = "chat", Succeeded = true, CreatedAt = DateTime.UtcNow }));
                await db.SaveChangesAsync();
            });
            await user.PostAsync("/api/ai/chat", Ask("হ্যালো")).ExpectStatus(429, "ai_limit");
        }
        finally
        {
            Ai.Enabled = true;
        }
    }
}
