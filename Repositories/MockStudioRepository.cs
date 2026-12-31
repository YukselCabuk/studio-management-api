using System.Globalization;
using StudioManagement.Models;
using StudioManagement.Services;

namespace StudioManagement.Repositories;

// Veritabanı olmadan çalışabilmek için örnek kayıtları uygulama belleğinde tutar.
public class MockStudioRepository : IStudioRepository
{
    private readonly object gate = new();
    private readonly List<Room> rooms = [new(1, "Salon 1"), new(2, "Salon 2"), new(3, "Salon 3")];
    private readonly List<Trainer> trainers = [new(1, "Ece", 600), new(2, "Deniz", 550), new(3, "Ada", 650), new(4, "Can", 500)];
    private readonly List<LessonType> lessonTypes = [new(1, "Reformer"), new(2, "Mat Pilates"), new(3, "Yoga")];
    private readonly List<Member> members = Enumerable.Range(1, 12)
        .Select(id => new Member(id, $"Örnek Üye {id:00}", 1800)).ToList();
    private readonly List<Enrollment> enrollments = Enumerable.Range(1, 12)
        .Select(id => new Enrollment(id, (id - 1) % 3 + 1)).ToList();
    private readonly List<Session> sessions;
    private readonly List<MembershipDue> dues;
    private readonly List<Booking> bookings = [];
    private readonly List<Package> packages = [
        new(1, "4 Ders Paketi", 4, 2400, 30, true),
        new(2, "8 Ders Paketi", 8, 4400, 45, true),
        new(3, "12 Ders Paketi", 12, 6000, 60, true)
    ];
    private readonly List<MemberPackage> memberPackages = [];
    private readonly List<Payment> payments = [];
    private readonly List<Invoice> invoices = [];
    private readonly Dictionary<int, int> invoiceSequences = [];
    private int nextSessionId = 5;
    private int nextMemberId = 13;
    private int nextBookingId = 1;
    private int nextPackageId = 4;
    private int nextMemberPackageId = 1;
    private int nextPaymentId = 1;
    private int nextInvoiceId = 1;
    private readonly StudioClock clock;
    private readonly bool dailyDemoDates;
    private readonly DateOnly seedDate;

    public MockStudioRepository(StudioClock clock, bool dailyDemoDates = false)
    {
        this.clock = clock;
        this.dailyDemoDates = dailyDemoDates;
        var today = clock.Today;
        seedDate = today;
        sessions = [
            new(1, today, new TimeOnly(17, 0), 1, 1, 1),
            new(2, today, new TimeOnly(18, 0), 2, 2, 2),
            new(3, today.AddDays(1), new TimeOnly(10, 0), 3, 3, 3),
            new(4, today.AddDays(-1), new TimeOnly(16, 0), 1, 1, 4)
        ];
        var period = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        dues = [new(1, period, 1800, true), new(2, period, 1800, false)];
    }

    // Bellek her zaman erişilebilirdir ama kalıcı değildir: API yeniden başlayınca kayıtlar sıfırlanır.
    public string StorageName => "Memory";
    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);

    // Kopya listeler ve değiştirilemez record'lar, verinin dışarıdan değiştirilmesini önler.

    // Salon, eğitmen ve ders türü
    public IReadOnlyList<Room> GetRooms() { lock (gate) return rooms.ToArray(); }
    public IReadOnlyList<LessonType> GetLessonTypes() => lessonTypes.ToArray();
    public IReadOnlyList<Trainer> GetTrainers() { lock (gate) return trainers.ToArray(); }
    public Trainer? GetTrainer(int id) { lock (gate) return trainers.Find(x => x.Id == id); }
    public void UpdateTrainer(Trainer trainer)
    {
        lock (gate) trainers[trainers.FindIndex(x => x.Id == trainer.Id)] = trainer;
    }

    // Ders programı
    public IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null)
    {
        lock (gate) return sessions.Select(x => dailyDemoDates
            ? x with { Date = clock.Today.AddDays(x.Date.DayNumber - seedDate.DayNumber) } : x)
            .Where(x => (!date.HasValue || x.Date == date) &&
            (!roomId.HasValue || x.RoomId == roomId)).OrderBy(x => x.Date).ThenBy(x => x.Time).ThenBy(x => x.Id).ToArray();
    }
    public Session? GetSession(int id) { lock (gate) return sessions.Find(x => x.Id == id); }
    public Session AddSession(Session session)
    {
        lock (gate)
        {
            var saved = session with { Id = nextSessionId++ };
            sessions.Add(saved);
            return saved;
        }
    }
    public void UpdateSession(Session session)
    {
        lock (gate) sessions[sessions.FindIndex(x => x.Id == session.Id)] = session;
    }

    // Üye ve aylık aidat tutarı
    public IReadOnlyList<Member> GetMembers() { lock (gate) return members.ToArray(); }
    public Member? GetMember(int id) { lock (gate) return members.Find(x => x.Id == id); }
    public Member AddMember(string name)
    {
        lock (gate)
        {
            var member = new Member(nextMemberId++, name, 0);
            members.Add(member);
            return member;
        }
    }
    public void UpdateMemberName(int id, string name)
    {
        lock (gate)
        {
            var index = members.FindIndex(x => x.Id == id);
            members[index] = members[index] with { Name = name };
        }
    }
    public void UpdateMonthlyFee(int id, decimal amount)
    {
        lock (gate)
        {
            var index = members.FindIndex(x => x.Id == id);
            members[index] = members[index] with { MonthlyFee = amount };
        }
    }

    // Üye ders kayıtları
    public IReadOnlyList<Enrollment> GetEnrollments(int memberId)
    {
        lock (gate) return enrollments.Where(x => x.MemberId == memberId).ToArray();
    }
    public void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds)
    {
        lock (gate)
        {
            enrollments.RemoveAll(x => x.MemberId == memberId);
            enrollments.AddRange(lessonTypeIds.Select(id => new Enrollment(memberId, id)));
        }
    }

    // Aylık ödeme kayıtları
    public MembershipDue? GetDue(int memberId, string period)
    {
        lock (gate) return dues.Find(x => x.MemberId == memberId && x.Period == period);
    }
    public void SaveDue(MembershipDue due)
    {
        lock (gate)
        {
            dues.RemoveAll(x => x.MemberId == due.MemberId && x.Period == due.Period);
            dues.Add(due);
        }
    }

    // Salon kapasitesi
    public void UpdateRoomCapacity(int roomId, int capacity)
    {
        lock (gate)
        {
            var index = rooms.FindIndex(x => x.Id == roomId);
            if (index < 0) throw new KeyNotFoundException("Salon bulunamadı.");
            rooms[index] = rooms[index] with { Capacity = capacity };
        }
    }

    // Oturum katılımcıları
    public IReadOnlyList<Booking> GetBookings(IReadOnlyCollection<int> sessionIds)
    {
        lock (gate) return bookings.Where(x => sessionIds.Contains(x.SessionId)).OrderBy(x => x.Id).ToArray();
    }
    public IReadOnlyList<Booking> GetBookingsForPackages(IReadOnlyCollection<int> memberPackageIds)
    {
        lock (gate) return bookings.Where(x => x.MemberPackageId is int id && memberPackageIds.Contains(id)).ToArray();
    }
    public Booking AddBooking(int sessionId, int memberId)
    {
        // Kilit, iki eşzamanlı isteğin son boş yeri veya paketin son dersini birlikte almasını önler.
        lock (gate)
        {
            var session = sessions.Find(x => x.Id == sessionId) ?? throw new KeyNotFoundException("Oturum bulunamadı.");
            var member = members.Find(x => x.Id == memberId) ?? throw new KeyNotFoundException("Üye bulunamadı.");
            var capacity = rooms.Single(x => x.Id == session.RoomId).Capacity;
            var current = bookings.Where(x => x.SessionId == sessionId).ToArray();
            if (current.Any(x => x.MemberId == memberId)) throw new ConflictException($"{member.Name} bu oturuma zaten kayıtlı.");
            if (current.Length >= capacity) throw new ConflictException("Oturum dolu. Salon kapasitesini artırabilir veya başka bir oturum seçebilirsiniz.");
            var usable = PackageRules.ChooseUsable(memberPackages.Where(x => x.MemberId == memberId),
                id => bookings.Count(x => x.MemberPackageId == id), session.Date);
            var booking = new Booking(nextBookingId++, sessionId, memberId, usable?.Id, DateTimeOffset.UtcNow);
            bookings.Add(booking);
            return booking;
        }
    }
    public (Member Member, int CancelledBookings) DeleteMember(int id, DateOnly today)
    {
        lock (gate)
        {
            var member = members.Find(x => x.Id == id) ?? throw new KeyNotFoundException("Üye bulunamadı; zaten silinmiş olabilir.");
            // Üye numaraları sayaçla verildiği için silinen üyenin numarası yeni üyeye geçmez.
            members.Remove(member);
            var cancelled = bookings.RemoveAll(x => x.MemberId == id && sessions.Find(s => s.Id == x.SessionId) is { } s && s.Date >= today);
            return (member, cancelled);
        }
    }
    public Booking CancelBooking(int bookingId)
    {
        lock (gate)
        {
            var booking = bookings.Find(x => x.Id == bookingId) ?? throw new KeyNotFoundException("Rezervasyon bulunamadı; liste yenilenmiş olabilir.");
            bookings.Remove(booking);
            return booking;
        }
    }

    // Paketler
    public IReadOnlyList<Package> GetPackages() { lock (gate) return packages.ToArray(); }
    public Package? GetPackage(int id) { lock (gate) return packages.Find(x => x.Id == id); }
    public Package AddPackage(Package package)
    {
        lock (gate)
        {
            var saved = package with { Id = nextPackageId++ };
            packages.Add(saved);
            return saved;
        }
    }
    public void UpdatePackage(Package package)
    {
        lock (gate)
        {
            var index = packages.FindIndex(x => x.Id == package.Id);
            if (index < 0) throw new KeyNotFoundException("Paket bulunamadı.");
            packages[index] = package;
        }
    }
    public IReadOnlyList<MemberPackage> GetMemberPackages(int memberId)
    {
        lock (gate) return memberPackages.Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.StartDate).ThenByDescending(x => x.Id).ToArray();
    }
    public IReadOnlyList<MemberPackage> GetMemberPackagesByIds(IReadOnlyCollection<int> ids)
    {
        lock (gate) return memberPackages.Where(x => ids.Contains(x.Id)).ToArray();
    }

    // Ödeme ve fatura
    public SaleResult RecordSale(Sale sale)
    {
        lock (gate)
        {
            if (!members.Exists(x => x.Id == sale.Member.Id)) throw new KeyNotFoundException("Üye bulunamadı.");
            if (sale.DuePeriod is string period)
            {
                if (dues.Find(x => x.MemberId == sale.Member.Id && x.Period == period) is { IsPaid: true })
                    throw new ConflictException($"{period} dönemi aidatı zaten ödenmiş.");
                dues.RemoveAll(x => x.MemberId == sale.Member.Id && x.Period == period);
                dues.Add(new MembershipDue(sale.Member.Id, period, sale.Total, true));
            }
            var payment = sale.Payment with { Id = nextPaymentId++ };
            payments.Add(payment);
            invoiceSequences[sale.InvoiceYear] = invoiceSequences.GetValueOrDefault(sale.InvoiceYear) + 1;
            var invoice = new Invoice(nextInvoiceId++,
                PackageRules.InvoiceNumber(sale.InvoicePrefix, sale.InvoiceYear, invoiceSequences[sale.InvoiceYear]),
                payment.CreatedAt, sale.Member.Id, sale.Member.Name, sale.Net, sale.Vat, sale.Total, sale.VatRate,
                payment.Id, [sale.Item]);
            invoices.Add(invoice);
            MemberPackage? granted = null;
            if (sale.Package is Package package && sale.PackageStart is DateOnly start)
            {
                granted = new MemberPackage(nextMemberPackageId++, sale.Member.Id, package.Id, package.Name,
                    package.LessonCount, package.Price, start, start.AddDays(package.ValidityDays - 1), invoice.Id, payment.CreatedAt);
                memberPackages.Add(granted);
            }
            return new SaleResult(invoice, payment, granted);
        }
    }
    public IReadOnlyList<Invoice> GetInvoices(int? memberId)
    {
        lock (gate) return invoices.Where(x => memberId is null || x.MemberId == memberId)
            .OrderByDescending(x => x.IssuedAt).ThenByDescending(x => x.Id).ToArray();
    }
    public Invoice? GetInvoice(int id) { lock (gate) return invoices.Find(x => x.Id == id); }
    public Payment? GetPayment(int id) { lock (gate) return payments.Find(x => x.Id == id); }
}
