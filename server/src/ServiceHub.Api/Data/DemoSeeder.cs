using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ServiceHub.Api.Access;
using ServiceHub.Api.Common;
using ServiceHub.Api.Domain;
using ServiceHub.Api.Domain.Entities;
using ServiceHub.Api.Features.Billing;

namespace ServiceHub.Api.Data;

/// <summary>
/// Fictional demo data for the public demo site and the README screenshots: one account per role (all with
/// <see cref="Password"/>), six published businesses with services, hours, page content, bookings and reviews,
/// one business waiting for verification with a field inspection, an open report and some notifications.
/// Turned on with <c>Seed:DemoData</c>. Runs once: it does nothing when the demo customer already exists.
/// Every person and business here is made up.
/// </summary>
public class DemoSeeder(AppDbContext db, IPasswordHasher<User> hasher, ILogger logger)
{
    public const string Password = "Demo@1234";

    /// <summary>Demo logins listed in the README. Phone numbers are placeholders; no SMS is ever sent to them.</summary>
    public static readonly (string Key, string Phone, string Name, string? Email)[] Accounts =
    [
        ("customer", "01900000001", "রাফিদ হাসান", "customer@demo.servicehub.bd"),
        ("customer2", "01900000002", "নুসরাত জাহান", "customer2@demo.servicehub.bd"),
        ("customer3", "01900000003", "তানভীর আহমেদ", "customer3@demo.servicehub.bd"),
        ("owner", "01900000010", "করিম উদ্দিন", "owner@demo.servicehub.bd"),
        ("manager", "01900000011", "সাবরিনা ইসলাম", "manager@demo.servicehub.bd"),
        ("staff", "01900000012", "জাহিদ হোসেন", "staff@demo.servicehub.bd"),
        ("page_moderator", "01900000013", "মিতু আক্তার", "pagemod@demo.servicehub.bd"),
        ("business_analyst", "01900000014", "ফাহিম রহমান", "banalyst@demo.servicehub.bd"),
        ("tutor_owner", "01900000015", "শারমিন সুলতানা", "tutor@demo.servicehub.bd"),
        ("admin", "01900000020", "আরিফ চৌধুরী", "admin@demo.servicehub.bd"),
        ("moderator", "01900000021", "নাদিয়া করিম", "moderator@demo.servicehub.bd"),
        ("inspector", "01900000022", "মাসুদ রানা", "inspector@demo.servicehub.bd"),
        ("support", "01900000024", "রুবিনা ইয়াসমিন", "support@demo.servicehub.bd"),
        ("platform_analyst", "01900000025", "ইমরান খান", "analyst@demo.servicehub.bd"),
        // Owners of the other demo businesses (not listed in the README, same password).
        ("owner_clean", "01900000031", "হাবিবুর রহমান", null),
        ("owner_salon", "01900000032", "ফারজানা হক", null),
        ("owner_it", "01900000033", "রাকিব হাসান", null),
        ("owner_electric", "01900000034", "আব্দুল মালেক", null),
        ("owner_photo", "01900000035", "সাকিব আল মামুন", null),
    ];

    private readonly Random _rng = new(42);
    private readonly Dictionary<string, User> _users = [];
    private readonly Dictionary<string, short> _roles = [];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        var marker = Phone.NormalizeBd(Accounts[0].Phone)!;
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Phone == marker, ct)) return;

        _roles.Clear();
        foreach (var r in await db.Roles.Where(r => r.BusinessId == null).ToListAsync(ct)) _roles[r.Key] = r.Id;
        var proPlan = await db.SubscriptionPlans.Where(p => p.Key == PlanCatalog.Pro).Select(p => p.Id).FirstAsync(ct);

        CreateUsers();
        Platform("admin", R.Admin);
        Platform("moderator", R.SystemModerator);
        Platform("inspector", R.Inspector, zoneId: 102); // Gazipur district and everything under it
        Platform("support", R.SupportAgent);
        Platform("platform_analyst", R.PlatformAnalyst);
        await db.SaveChangesAsync(ct);

        // ---------- Businesses ----------
        var ac = NewBusiness("owner", "কুলব্রিজ এসি সার্ভিস", "coolbridge-ac-service", 5, 10102, "blue",
            "এসি সার্ভিসিং, গ্যাস রিফিল ও ইনস্টলেশন — মিরপুরে ঘরে বসে।",
            "২০১৬ সাল থেকে মিরপুর ও আশেপাশের এলাকায় সব ব্র্যান্ডের স্প্লিট ও উইন্ডো এসির সার্ভিসিং, মেরামত ও ইনস্টলেশন করছি। প্রশিক্ষিত টেকনিশিয়ান, আসল যন্ত্রাংশ এবং কাজের পর ৩০ দিনের সার্ভিস ওয়ারেন্টি।",
            "মিরপুর ১০, ঢাকা", 2016, home: true, emergency: true);
        var clean = NewBusiness("owner_clean", "ঝকঝক ক্লিনিং সলিউশন", "jhokjhok-cleaning", 2, 10101, "teal",
            "বাসা, অফিস ও ডিপ ক্লিনিং — প্রশিক্ষিত টিম ও নিরাপদ কেমিক্যাল।",
            "ধানমন্ডি ও আশেপাশে বাসা, অফিস, সোফা-কার্পেট আর কিচেন ডিপ ক্লিনিং। নিজেদের যন্ত্রপাতি ও পরিবেশবান্ধব কেমিক্যাল নিয়ে আসি।",
            "ধানমন্ডি ২৭, ঢাকা", 2019, home: true);
        var salon = NewBusiness("owner_salon", "স্টাইল জোন সেলুন", "style-zone-salon", 3, 10104, "rose",
            "হেয়ারকাট, ফেসিয়াল ও ব্রাইডাল মেকআপ — গুলশানে।",
            "নারী ও পুরুষ দুজনের জন্য আধুনিক সেলুন। অভিজ্ঞ স্টাইলিস্ট, স্বাস্থ্যসম্মত পরিবেশ আর আগে থেকে বুক করলে অপেক্ষা ছাড়াই সেবা।",
            "গুলশান ১, ঢাকা", 2018);
        var it = NewBusiness("owner_it", "টেকফিক্স আইটি সাপোর্ট", "techfix-it-support", 8, 10103, "violet",
            "ল্যাপটপ-ডেস্কটপ মেরামত, নেটওয়ার্ক ও সফটওয়্যার সাপোর্ট।",
            "উত্তরায় বাসা ও ছোট অফিসের জন্য কম্পিউটার মেরামত, উইন্ডোজ সেটআপ, ওয়াই-ফাই নেটওয়ার্ক আর ডাটা রিকভারি।",
            "উত্তরা সেক্টর ৭, ঢাকা", 2020, home: true);
        var electric = NewBusiness("owner_electric", "পাওয়ারলাইন ইলেকট্রিক", "powerline-electric", 1, 10201, "orange",
            "ওয়্যারিং, আইপিএস ও জরুরি ইলেকট্রিক্যাল কাজ — গাজীপুরে।",
            "গাজীপুর সদরে বাসা ও দোকানের ওয়্যারিং, ফ্যান-লাইট ফিটিং, আইপিএস ইনস্টলেশন এবং ২৪ ঘণ্টা জরুরি সেবা।",
            "জয়দেবপুর, গাজীপুর", 2015, home: true, emergency: true);
        var photo = NewBusiness("owner_photo", "ক্যাপচার মোমেন্টস", "capture-moments", 7, 10105, "slate",
            "বিয়ে, জন্মদিন ও প্রোডাক্ট ফটোগ্রাফি।",
            "মোহাম্মদপুর ভিত্তিক ফটোগ্রাফি টিম। বিয়ে, গায়ে হলুদ, জন্মদিন, কর্পোরেট ইভেন্ট ও অনলাইন শপের প্রোডাক্ট শুট।",
            "মোহাম্মদপুর, ঢাকা", 2017);
        var tutor = NewBusiness("tutor_owner", "গ্রিন লিফ হোম টিউটর", "green-leaf-home-tutor", 10, 10204, "green",
            "টঙ্গীতে ক্লাস ১–১০ এর জন্য বাসায় গিয়ে পড়ানো।",
            "অভিজ্ঞ বিশ্ববিদ্যালয় শিক্ষার্থী ও শিক্ষকদের দিয়ে বাংলা ও ইংরেজি মাধ্যমের ক্লাস ১–১০ এর হোম টিউশন।",
            "টঙ্গী, গাজীপুর", 2022, home: true, published: false);

        // ---------- Services ----------
        var acServices = Services(ac, 5,
            ("এসি সার্ভিসিং (জেট ওয়াশ)", PriceType.Fixed, 1200m, null, 60, true),
            ("গ্যাস রিফিল (R-32/R-410)", PriceType.StartingFrom, 3500m, null, 90, true),
            ("নতুন এসি ইনস্টলেশন", PriceType.Fixed, 4500m, null, 120, false),
            ("এসি মেরামত ও ডায়াগনসিস", PriceType.Range, 800m, 5000m, 60, false));
        acServices[0].BookingFields.Add(new ServiceBookingField { Label = "এসির টন", FieldType = BookingFieldType.Select, Options = ["১ টন", "১.৫ টন", "২ টন"], IsRequired = true });
        acServices[0].BookingFields.Add(new ServiceBookingField { Label = "এসির ব্র্যান্ড", FieldType = BookingFieldType.ShortText, Placeholder = "যেমন: গ্রি, ওয়ালটন", SortOrder = 1 });
        var cleanServices = Services(clean, 2,
            ("ফুল হোম ডিপ ক্লিনিং", PriceType.StartingFrom, 6000m, null, 240, true),
            ("সোফা ও কার্পেট ক্লিনিং", PriceType.Fixed, 2500m, null, 120, false),
            ("কিচেন ডিপ ক্লিনিং", PriceType.Fixed, 3000m, null, 150, false));
        var salonServices = Services(salon, 3,
            ("হেয়ারকাট ও স্টাইলিং", PriceType.Fixed, 600m, null, 45, true),
            ("গোল্ড ফেসিয়াল", PriceType.Fixed, 1800m, null, 60, false),
            ("ব্রাইডাল মেকআপ", PriceType.StartingFrom, 12000m, null, 180, true));
        var itServices = Services(it, 8,
            ("উইন্ডোজ সেটআপ ও ড্রাইভার", PriceType.Fixed, 1000m, null, 60, true),
            ("ল্যাপটপ মেরামত", PriceType.Range, 500m, 8000m, 90, false),
            ("ওয়াই-ফাই নেটওয়ার্ক সেটআপ", PriceType.Fixed, 1500m, null, 60, false));
        var electricServices = Services(electric, 1,
            ("ফ্যান ও লাইট ফিটিং", PriceType.Fixed, 400m, null, 30, true),
            ("আইপিএস ইনস্টলেশন", PriceType.Fixed, 1500m, null, 90, false),
            ("ফুল হাউজ ওয়্যারিং", PriceType.ContactForPrice, null, null, 480, false));
        var photoServices = Services(photo, 7,
            ("বিয়ের ফটোগ্রাফি (ফুল ডে)", PriceType.StartingFrom, 25000m, null, 480, true),
            ("জন্মদিনের ফটোগ্রাফি", PriceType.Fixed, 6000m, null, 180, false),
            ("প্রোডাক্ট ফটোশুট (২০টি ছবি)", PriceType.Fixed, 4000m, null, 120, false));
        Services(tutor, 10,
            ("ক্লাস ১–৫ হোম টিউশন (মাসিক)", PriceType.Fixed, 4000m, null, 60, true),
            ("ক্লাস ৬–১০ হোম টিউশন (মাসিক)", PriceType.Fixed, 6000m, null, 90, false));

        // ---------- Team of the AC business (one account per business role) ----------
        var staffMember = Member(ac, "staff", R.BusinessStaff, "সিনিয়র টেকনিশিয়ান", show: true);
        Member(ac, "manager", R.BusinessManager, "অপারেশন ম্যানেজার", show: true);
        Member(ac, "page_moderator", R.PageModerator, "কাস্টমার কেয়ার");
        Member(ac, "business_analyst", R.BusinessAnalyst, "হিসাব ও রিপোর্ট");
        await db.SaveChangesAsync(ct);

        // ---------- Page content ----------
        Content(ac,
            [("shield", "৩০ দিনের ওয়ারেন্টি", "সার্ভিসের পর একই সমস্যা হলে বিনা খরচে আবার দেখে দিই।"),
             ("clock", "সময়মতো উপস্থিতি", "বুক করা সময়ের ১৫ মিনিটের মধ্যে টেকনিশিয়ান পৌঁছায়।"),
             ("award", "প্রশিক্ষিত টেকনিশিয়ান", "সব টেকনিশিয়ানের ৫ বছরের বেশি অভিজ্ঞতা।")],
            [("সার্ভিসিংয়ে কত সময় লাগে?", "একটি স্প্লিট এসির জেট ওয়াশ সার্ভিসিংয়ে সাধারণত ৪৫–৬০ মিনিট লাগে।"),
             ("গ্যাস রিফিলের দাম কেন আলাদা?", "এসির টন ও কতটা গ্যাস লাগবে তার উপর দাম নির্ভর করে। টেকনিশিয়ান দেখে চূড়ান্ত দাম জানাবেন।")],
            ("গরমের অফার: সার্ভিসিংয়ে ১০% ছাড়", "এই মাসে অ্যাপ থেকে বুক করলে এসি সার্ভিসিংয়ে ১০% ছাড়। শুধু মিরপুর ও কাফরুল এলাকায়।"));
        Content(clean,
            [("leaf", "পরিবেশবান্ধব কেমিক্যাল", "শিশু ও পোষা প্রাণীর জন্য নিরাপদ।"), ("users", "যাচাই করা টিম", "সব কর্মীর এনআইডি যাচাই করা।")],
            [("নিজেদের যন্ত্রপাতি আনেন?", "হ্যাঁ, ভ্যাকুয়াম, স্টিমার ও সব কেমিক্যাল আমরা নিয়ে আসি।")],
            ("ঈদের আগে ডিপ ক্লিনিং বুকিং চলছে", "ঈদের আগের সপ্তাহের স্লট দ্রুত শেষ হয়ে যায়, আগেই বুক করুন।"));
        Content(salon,
            [("sparkles", "প্রিমিয়াম প্রোডাক্ট", "শুধু আসল ব্র্যান্ডের প্রোডাক্ট ব্যবহার করি।"), ("heart", "আলাদা লেডিস সেকশন", "নারীদের জন্য আলাদা ও নিরিবিলি জায়গা।")],
            [("ব্রাইডাল মেকআপের জন্য কতদিন আগে বুক করব?", "অন্তত দুই সপ্তাহ আগে বুক করলে ট্রায়াল সেশনও দেওয়া যায়।")], null);
        Content(it,
            [("wrench", "একই দিনে সমাধান", "বেশিরভাগ সমস্যা একই দিনে ঠিক করে দিই।"), ("wallet", "কাজ না হলে টাকা নেই", "সমস্যা সমাধান না হলে কোনো চার্জ নেই।")],
            [("ডাটা হারানোর ভয় আছে?", "কাজের আগে আপনার অনুমতি নিয়ে ব্যাকআপ নিয়ে রাখি।")], null);
        Content(electric,
            [("truck", "২৪ ঘণ্টা জরুরি সেবা", "রাতেও শর্ট সার্কিট বা বিদ্যুৎ বিভ্রাটে সাহায্য।"), ("shield", "নিরাপত্তা আগে", "সব কাজ বিএসটিআই অনুমোদিত তার ও সরঞ্জামে।")],
            [], null);
        Content(photo,
            [("award", "১০০+ বিয়ের অভিজ্ঞতা", "ঢাকা ও আশেপাশে শতাধিক বিয়ের ছবি তুলেছি।"), ("clock", "দ্রুত ডেলিভারি", "এডিট করা ছবি ৭ দিনের মধ্যে।")],
            [("কতগুলো ছবি পাব?", "ফুল ডে প্যাকেজে ৩০০+ এডিট করা ছবি ও একটি অনলাইন গ্যালারি।")], null);
        await db.SaveChangesAsync(ct);

        // ---------- Subscriptions ----------
        var now = DateTime.UtcNow;
        db.BusinessSubscriptions.Add(new BusinessSubscription
        {
            BusinessId = ac.Id, PlanId = proPlan, Status = SubscriptionStatus.Active, Cycle = BillingCycle.Monthly,
            CurrentPeriodStart = now.AddDays(-10), CurrentPeriodEnd = now.AddDays(20),
        });
        foreach (var b in new[] { clean, salon, it, electric, photo })
            db.BusinessSubscriptions.Add(new BusinessSubscription
            {
                BusinessId = b.Id, PlanId = proPlan, Status = SubscriptionStatus.Trialing, TrialEndsAt = now.AddDays(_rng.Next(5, 14)),
            });

        // ---------- Bookings and reviews ----------
        var customers = new[] { _users["customer"], _users["customer2"], _users["customer3"] };
        string[] goodComments =
        [
            "খুব ভালো সার্ভিস। সময়মতো এসেছে আর কাজও পরিষ্কার।",
            "দাম ঠিকঠাক, ব্যবহার অমায়িক। আবার নেব।",
            "প্রথমবার অ্যাপ থেকে বুক করলাম, অভিজ্ঞতা দারুণ।",
            "কাজ ভালো হয়েছে, তবে আসতে একটু দেরি হয়েছিল।",
            "রেকমেন্ড করছি। সমস্যা দ্রুত ধরে ফেলেছে।",
            "পরিচ্ছন্ন কাজ, কোনো বাড়তি টাকা চায়নি।",
        ];
        string[] replies =
        [
            "আপনার মতামতের জন্য ধন্যবাদ! আবার সেবা দিতে পেরে খুশি হব।",
            "ধন্যবাদ। দেরির জন্য দুঃখিত, পরের বার আরও সময়মতো আসব।",
        ];

        var today = BdTime.Today();
        await PastBookingsAsync(ac, acServices, customers, 28, staffMember, goodComments, replies, ct);
        await PastBookingsAsync(clean, cleanServices, customers, 9, null, goodComments, replies, ct);
        await PastBookingsAsync(salon, salonServices, customers, 12, null, goodComments, replies, ct);
        await PastBookingsAsync(it, itServices, customers, 7, null, goodComments, replies, ct);
        await PastBookingsAsync(electric, electricServices, customers, 6, null, goodComments, replies, ct);
        await PastBookingsAsync(photo, photoServices, customers, 4, null, goodComments, replies, ct);

        // Upcoming work for the AC business: today (on the way), tomorrow and later, plus a new pending request.
        await NewBookingAsync(ac, acServices[0], customers[0], today, new TimeOnly(11, 0), BookingStatus.Confirmed, staffMember, WorkProgress.OnTheWay, ct);
        await NewBookingAsync(ac, acServices[1], customers[1], today.AddDays(1), new TimeOnly(15, 0), BookingStatus.Confirmed, staffMember, null, ct);
        await NewBookingAsync(ac, acServices[2], customers[2], today.AddDays(3), new TimeOnly(10, 0), BookingStatus.Confirmed, null, null, ct);
        await NewBookingAsync(ac, acServices[3], customers[0], today.AddDays(2), new TimeOnly(17, 0), BookingStatus.Pending, null, null, ct);
        await NewBookingAsync(ac, acServices[0], customers[1], today.AddDays(4), new TimeOnly(12, 0), BookingStatus.Pending, null, null, ct);
        await NewBookingAsync(clean, cleanServices[0], customers[0], today.AddDays(5), new TimeOnly(9, 0), BookingStatus.Confirmed, null, null, ct);
        await NewBookingAsync(salon, salonServices[0], customers[0], today.AddDays(1), new TimeOnly(18, 0), BookingStatus.Pending, null, null, ct);
        await db.SaveChangesAsync(ct);

        // ---------- Staff leave (pending, for the manager to decide) ----------
        db.StaffLeaves.Add(new StaffLeave
        {
            BusinessId = ac.Id, MemberId = staffMember.Id, StartDate = today.AddDays(8), EndDate = today.AddDays(9),
            Reason = "পারিবারিক অনুষ্ঠান",
        });

        // ---------- Verification queue: the tutor business is waiting, with a field visit for the inspector ----------
        var request = new VerificationRequest
        {
            BusinessId = tutor.Id, SubmittedBy = tutor.OwnerId, Status = VerificationStatus.UnderReview, RequiresInspection = true,
            AssignedModeratorId = _users["moderator"].Id, SubmittedAt = now.AddDays(-2), ReviewStartedAt = now.AddDays(-1),
            BusinessSnapshot = System.Text.Json.JsonSerializer.SerializeToDocument(new
            {
                tutor.Name, tutor.Slug, Category = "শিক্ষা", tutor.ShortDescription, tutor.Description, tutor.AddressLine,
                Zone = "টঙ্গী", tutor.OffersHomeService,
            }, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
        };
        db.VerificationRequests.Add(request);
        db.Inspections.Add(new Inspection
        {
            BusinessId = tutor.Id, ZoneId = 10204, Type = InspectionType.VerificationVisit, VerificationRequestId = request.Id,
            InspectorId = _users["inspector"].Id, RequestedBy = _users["moderator"].Id, ScheduledFor = BdTime.ToUtc(today.AddDays(1), new TimeOnly(11, 0)),
        });

        // ---------- An open report for the moderator ----------
        db.Reports.Add(new Report
        {
            ReporterId = customers[2].Id, TargetType = ReportTarget.Business, TargetBusinessId = photo.Id,
            Reason = ReportReason.MisleadingInformation, Description = "পেজে লেখা ৭ দিনে ছবি দেবে, কিন্তু আমি ১৫ দিন পরে পেয়েছি।",
            CreatedAt = now.AddHours(-20),
        });

        // ---------- Saved businesses and notifications ----------
        db.Favourites.Add(new Favourite { UserId = customers[0].Id, BusinessId = ac.Id });
        db.Favourites.Add(new Favourite { UserId = customers[0].Id, BusinessId = salon.Id });
        db.Favourites.Add(new Favourite { UserId = customers[0].Id, BusinessId = it.Id });
        Notify(customers[0], WorkspaceType.Customer, null, "booking.confirmed", "আপনার বুকিং নিশ্চিত হয়েছে", "কুলব্রিজ এসি সার্ভিস আজকের এসি সার্ভিসিং নিশ্চিত করেছে।", "/me/bookings");
        Notify(customers[0], WorkspaceType.Customer, null, "booking.progress", "টেকনিশিয়ান রওনা দিয়েছেন", "জাহিদ হোসেন আপনার ঠিকানার পথে আছেন।", "/me/bookings");
        Notify(_users["owner"], WorkspaceType.Business, ac.Id, "booking.created", "নতুন বুকিং অনুরোধ", "রাফিদ হাসান এসি মেরামত ও ডায়াগনসিস বুক করেছেন।", $"/w/{ac.Id}/bookings");
        Notify(_users["owner"], WorkspaceType.Business, ac.Id, "leave.requested", "ছুটির আবেদন", "জাহিদ হোসেন দুই দিনের ছুটি চেয়েছেন।", $"/w/{ac.Id}/team/leave");
        Notify(_users["moderator"], WorkspaceType.Moderation, null, "report.created", "নতুন রিপোর্ট", "ক্যাপচার মোমেন্টস সম্পর্কে একটি রিপোর্ট এসেছে।", "/moderation/reports");
        Notify(_users["inspector"], WorkspaceType.Inspection, null, "inspection.assigned", "নতুন পরিদর্শন", "গ্রিন লিফ হোম টিউটর — টঙ্গী, আগামীকাল সকাল ১১টা।", "/inspections");

        await db.SaveChangesAsync(ct);
        logger.LogWarning("Seeded demo data: {Accounts} accounts, password {Password}. Turn Seed:DemoData off for a real launch.", Accounts.Length, Password);
    }

    // ---------- helpers ----------

    private void CreateUsers()
    {
        var at = DateTime.UtcNow.AddDays(-90);
        foreach (var (key, phone, name, email) in Accounts)
        {
            var user = new User
            {
                FullName = name, Phone = Phone.NormalizeBd(phone)!, Email = email, PhoneVerifiedAt = at, CreatedAt = at,
                ZoneId = key.StartsWith("customer") ? 10102 : null, AddressLine = key.StartsWith("customer") ? "মিরপুর, ঢাকা" : null,
            };
            user.PasswordHash = hasher.HashPassword(user, Password);
            db.Users.Add(user);
            _users[key] = user;
        }
    }

    private void Platform(string userKey, string role, int? zoneId = null) =>
        db.PlatformRoleAssignments.Add(new PlatformRoleAssignment
        {
            UserId = _users[userKey].Id, RoleId = _roles[role], ZoneId = zoneId, GrantedBy = _users["admin"].Id,
            ValidFrom = DateTime.UtcNow.AddDays(-60),
        });

    private Business NewBusiness(string ownerKey, string name, string slug, int categoryId, int zoneId, string theme,
        string shortDescription, string description, string address, short year, bool home = false, bool emergency = false, bool published = true)
    {
        var owner = _users[ownerKey];
        var created = DateTime.UtcNow.AddDays(-80);
        var b = new Business
        {
            OwnerId = owner.Id, Name = name, Slug = slug, CategoryId = categoryId, ZoneId = zoneId, ThemeKey = theme, HeaderStyle = "color",
            ShortDescription = shortDescription, Description = description, AddressLine = address, EstablishedYear = year,
            Phone = owner.Phone, Email = owner.Email, OffersHomeService = home, OffersEmergencyService = emergency, Languages = ["bn"],
            Status = published ? BusinessStatus.Published : BusinessStatus.Draft,
            VerificationStatus = published ? VerificationStatus.Approved : VerificationStatus.UnderReview,
            OnboardingStep = 5, PublishedAt = published ? created.AddDays(2) : null, CreatedAt = created,
            BookingSettings = new BusinessBookingSettings { CancellationPolicy = "বুকিংয়ের ২ ঘণ্টা আগে পর্যন্ত বিনা খরচে বাতিল করা যায়।" },
        };
        b.Members.Add(new BusinessMember { UserId = owner.Id, RoleId = _roles[R.BusinessOwner], JoinedAt = created, Title = "স্বত্বাধিকারী", ShowOnProfile = true });
        // Saturday to Thursday 9am–8pm, Friday afternoon only.
        for (short day = 0; day <= 5; day++) b.Hours.Add(new BusinessHour { DayOfWeek = day, OpensAt = new(9, 0), ClosesAt = new(20, 0) });
        b.Hours.Add(new BusinessHour { DayOfWeek = 6, OpensAt = new(15, 0), ClosesAt = new(20, 0) });
        db.Businesses.Add(b);
        return b;
    }

    private List<Service> Services(Business b, int categoryId, params (string Name, PriceType Type, decimal? Price, decimal? Max, short Minutes, bool Featured)[] items)
    {
        var list = items.Select((s, i) => new Service
        {
            BusinessId = b.Id, CategoryId = categoryId, Name = s.Name, Slug = Slugs.Create(s.Name), PriceType = s.Type, Price = s.Price,
            PriceMax = s.Max, DurationMinutes = s.Minutes, IsFeatured = s.Featured, FeaturedOrder = s.Featured ? (short)i : null,
            ShortDescription = $"{s.Name} — অভিজ্ঞ টিম দিয়ে, নির্ধারিত সময়ে।", ViewCount = _rng.Next(40, 400),
        }).ToList();
        b.Services.AddRange(list);
        return list;
    }

    private BusinessMember Member(Business b, string userKey, string role, string title, bool show = false)
    {
        var m = new BusinessMember
        {
            BusinessId = b.Id, UserId = _users[userKey].Id, RoleId = _roles[role], Title = title, ShowOnProfile = show,
            JoinedAt = DateTime.UtcNow.AddDays(-70), InvitedBy = b.OwnerId,
        };
        db.BusinessMembers.Add(m);
        return m;
    }

    private void Content(Business b, (string Icon, string Title, string Text)[] highlights, (string Q, string A)[] faqs, (string Title, string Body)? notice)
    {
        short i = 0;
        foreach (var h in highlights) db.BusinessHighlights.Add(new BusinessHighlight { BusinessId = b.Id, IconKey = h.Icon, Title = h.Title, Description = h.Text, SortOrder = i++ });
        i = 0;
        foreach (var f in faqs) db.BusinessFaqs.Add(new BusinessFaq { BusinessId = b.Id, Question = f.Q, Answer = f.A, SortOrder = i++ });
        if (notice is { } n)
            db.BusinessNotices.Add(new BusinessNotice
            {
                BusinessId = b.Id, Title = n.Title, Body = n.Body, IsPinned = true, ExpiresAt = DateTime.UtcNow.AddDays(30),
                NotifiedAt = DateTime.UtcNow.AddDays(-1), CreatedBy = b.OwnerId,
            });
    }

    private readonly Dictionary<(Guid, Guid), BusinessCustomer> _crm = [];
    private readonly Dictionary<Guid, List<short>> _serviceRatings = [];

    private BusinessCustomer Crm(Business b, User u)
    {
        if (_crm.TryGetValue((b.Id, u.Id), out var c)) return c;
        c = new BusinessCustomer { BusinessId = b.Id, UserId = u.Id, DisplayName = u.FullName, Phone = u.Phone, Email = u.Email };
        db.BusinessCustomers.Add(c);
        _crm[(b.Id, u.Id)] = c;
        return c;
    }

    private async Task<string> NumberAsync(CancellationToken ct)
    {
        var seq = await db.Database.SqlQuery<long>($"SELECT nextval('booking_number_seq') AS \"Value\"").SingleAsync(ct);
        return $"SH-{BdTime.Today():yy}-{seq:D6}";
    }

    private async Task<Booking> NewBookingAsync(Business b, Service s, User customer, DateOnly date, TimeOnly time, BookingStatus status,
        BusinessMember? assignee, WorkProgress? progress, CancellationToken ct)
    {
        var start = BdTime.ToUtc(date, time);
        var created = start < DateTime.UtcNow ? start.AddDays(-_rng.Next(1, 4)) : DateTime.UtcNow.AddHours(-_rng.Next(2, 30));
        var crm = Crm(b, customer);
        var booking = new Booking
        {
            BookingNumber = await NumberAsync(ct), BusinessId = b.Id, ServiceId = s.Id, BusinessCustomer = crm, CustomerUserId = customer.Id,
            AssignedMemberId = assignee?.Id, StartAt = start, EndAt = start.AddMinutes(s.DurationMinutes), Status = status,
            ServiceName = s.Name, DurationMinutes = s.DurationMinutes, PriceType = s.PriceType, QuotedPrice = s.Price,
            CustomerName = customer.FullName, CustomerPhone = customer.Phone, ServiceAddress = b.OffersHomeService ? "বাসা ১২, রোড ৩, মিরপুর ১০, ঢাকা" : null,
            CustomerNote = _rng.Next(3) == 0 ? "গেটে এসে ফোন দেবেন।" : null, Progress = progress, ProgressAt = progress is null ? null : DateTime.UtcNow.AddMinutes(-15),
            CreatedAt = created,
        };
        booking.History.Add(new BookingStatusHistory { ToStatus = BookingStatus.Pending, ChangedBy = customer.Id, Actor = ActorType.Customer, CreatedAt = created });
        if (status is BookingStatus.Confirmed or BookingStatus.Completed or BookingStatus.Cancelled)
        {
            booking.ConfirmedAt = created.AddHours(1);
            booking.History.Add(new BookingStatusHistory { FromStatus = BookingStatus.Pending, ToStatus = BookingStatus.Confirmed, ChangedBy = b.OwnerId, Actor = ActorType.Business, CreatedAt = created.AddHours(1) });
        }
        foreach (var f in s.BookingFields)
            booking.FieldResponses.Add(new BookingFieldResponse { FieldId = f.Id, Label = f.Label, ValueText = f.Options?.FirstOrDefault() ?? "গ্রি" });
        db.Bookings.Add(booking);
        crm.TotalBookings++;
        crm.FirstBookingAt = crm.FirstBookingAt is null || start < crm.FirstBookingAt ? start : crm.FirstBookingAt;
        if (start > DateTime.UtcNow && status is BookingStatus.Pending or BookingStatus.Confirmed)
            crm.NextBookingAt = crm.NextBookingAt is null || start < crm.NextBookingAt ? start : crm.NextBookingAt;
        s.BookingCount++;
        s.LastBookedAt = created > (s.LastBookedAt ?? DateTime.MinValue) ? created : s.LastBookedAt;
        return booking;
    }

    /// <summary>Completed bookings over the last 60 days (plus one cancellation), most with a review.</summary>
    private async Task PastBookingsAsync(Business b, List<Service> services, User[] customers, int count, BusinessMember? assignee,
        string[] comments, string[] replies, CancellationToken ct)
    {
        var today = BdTime.Today();
        var ratings = new List<short>();
        TimeOnly[] times = [new(10, 0), new(12, 0), new(15, 0), new(17, 0)];
        for (var i = 0; i < count; i++)
        {
            var date = today.AddDays(-(int)Math.Round(2 + (58.0 * (count - i) / count)));
            var service = services[_rng.Next(services.Count)];
            var customer = customers[i % customers.Length];
            var cancelled = i == count / 2;
            var booking = await NewBookingAsync(b, service, customer, date, times[_rng.Next(times.Length)],
                cancelled ? BookingStatus.Cancelled : BookingStatus.Completed, assignee, null, ct);
            if (cancelled)
            {
                booking.CancelledAt = booking.StartAt.AddHours(-5);
                booking.CancelledBy = ActorType.Customer;
                booking.CancellationReason = "ওই দিন বাসায় থাকব না।";
                booking.History.Add(new BookingStatusHistory { FromStatus = BookingStatus.Confirmed, ToStatus = BookingStatus.Cancelled, ChangedBy = customer.Id, Actor = ActorType.Customer, Reason = booking.CancellationReason, CreatedAt = booking.CancelledAt.Value });
                continue;
            }

            var price = service.Price ?? 2000m;
            if (service.PriceType == PriceType.Range) price = Math.Round((service.Price!.Value + service.PriceMax!.Value) / 2 / 100) * 100;
            booking.FinalPrice = price;
            booking.PaymentStatus = PaymentStatus.Paid;
            booking.CompletedAt = booking.EndAt;
            booking.History.Add(new BookingStatusHistory { FromStatus = BookingStatus.Confirmed, ToStatus = BookingStatus.Completed, ChangedBy = assignee?.UserId ?? b.OwnerId, Actor = ActorType.Business, CreatedAt = booking.EndAt });

            var crm = booking.BusinessCustomer;
            crm.CompletedBookings++;
            crm.LifetimeValue += price;
            crm.LastVisitAt = crm.LastVisitAt is null || booking.StartAt > crm.LastVisitAt ? booking.StartAt : crm.LastVisitAt;
            crm.FavouriteServiceId ??= service.Id;
            if (crm.CompletedBookings >= 4) { crm.IsVip = true; crm.Tags = ["নিয়মিত"]; }
            b.CompletedBookingCount++;

            if (_rng.Next(10) < 7)
            {
                var rating = (short)(_rng.Next(10) < 7 ? 5 : 4);
                if (i == 1) rating = 3;
                var review = new Review
                {
                    BookingId = booking.Id, BusinessId = b.Id, ServiceId = service.Id, CustomerId = customer.Id, Rating = rating,
                    Comment = rating == 3 ? comments[3] : comments[_rng.Next(comments.Length)], CreatedAt = booking.EndAt.AddHours(5),
                };
                db.Reviews.Add(review);
                if (_rng.Next(2) == 0 || rating == 3)
                    db.ReviewReplies.Add(new ReviewReply { ReviewId = review.Id, AuthorId = b.OwnerId, Body = rating == 3 ? replies[1] : replies[0], CreatedAt = booking.EndAt.AddDays(1) });
                ratings.Add(rating);
                if (!_serviceRatings.TryGetValue(service.Id, out var list)) _serviceRatings[service.Id] = list = [];
                list.Add(rating);
                service.AvgRating = Math.Round((decimal)list.Average(r => r), 2);
            }
        }
        b.ReviewCount = ratings.Count;
        b.AvgRating = ratings.Count == 0 ? 0 : Math.Round((decimal)ratings.Average(r => r), 2);
        b.AvgResponseMinutes = _rng.Next(15, 90);
        b.HealthScore = (short)_rng.Next(72, 96);
        b.HealthScoreUpdatedAt = DateTime.UtcNow.AddDays(-1);
    }

    private void Notify(User to, WorkspaceType workspace, Guid? businessId, string type, string title, string body, string url) =>
        db.Notifications.Add(new Notification
        {
            RecipientId = to.Id, Workspace = workspace, BusinessId = businessId, Type = type, Title = title, Body = body, ActionUrl = url,
            CreatedAt = DateTime.UtcNow.AddMinutes(-_rng.Next(10, 600)),
        });
}
