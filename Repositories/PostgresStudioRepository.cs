using Npgsql;
using StudioManagement.Models;
using StudioManagement.Services;

namespace StudioManagement.Repositories;

// Kayıtları kalıcı saklamak için aynı veri işlemlerini PostgreSQL’de yürütür.
// Aynı sözleşme ve modeller: Controller / Service / DTO katmanları değişmez.
public class PostgresStudioRepository(NpgsqlDataSource dataSource) : IStudioRepository
{
    public void CheckConnection()
    {
        using var command = dataSource.CreateCommand("""
            SELECT id, name FROM studio.rooms LIMIT 0;
            SELECT id, name, hourly_fee FROM studio.trainers LIMIT 0;
            SELECT id, name FROM studio.lesson_types LIMIT 0;
            SELECT id, session_date, start_time, lesson_type_id, room_id, trainer_id FROM studio.sessions LIMIT 0;
            SELECT id, name, monthly_fee, deleted_at FROM studio.members LIMIT 0;
            SELECT member_id, lesson_type_id FROM studio.enrollments LIMIT 0;
            SELECT member_id, period, amount, is_paid FROM studio.membership_dues LIMIT 0;
            SELECT capacity FROM studio.rooms LIMIT 0;
            SELECT id, name, lesson_count, price, validity_days, active FROM studio.packages LIMIT 0;
            SELECT id, member_id, amount, brand, last4, holder, auth_code, is_demo, created_at FROM studio.payments LIMIT 0;
            SELECT year, last_number FROM studio.invoice_sequences LIMIT 0;
            SELECT id, number, issued_at, member_id, member_name, net, vat, total, vat_rate, payment_id FROM studio.invoices LIMIT 0;
            SELECT invoice_id, position, kind, ref, description, quantity, unit_price FROM studio.invoice_items LIMIT 0;
            SELECT id, member_id, package_id, name, lesson_count, price, start_date, end_date, invoice_id, created_at FROM studio.member_packages LIMIT 0;
            SELECT id, session_id, member_id, member_package_id, created_at FROM studio.bookings LIMIT 0;
            """);
        command.ExecuteNonQuery();
    }

    public string StorageName => "Postgres";

    // Veritabanına kısa bir sorgu gönderir; ulaşılamazsa hata fırlatmak yerine false döner.
    public async Task<bool> PingAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1 FROM studio.rooms LIMIT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return true;
        }
        catch (Exception error) when (error is NpgsqlException or OperationCanceledException or TimeoutException)
        {
            return false;
        }
    }

    // Salon, eğitmen ve ders türü
    public IReadOnlyList<Room> GetRooms() => Query("SELECT id, name, capacity FROM studio.rooms ORDER BY id",
        row => new Room(row.GetInt32(0), row.GetString(1), row.GetInt32(2)));
    public IReadOnlyList<Trainer> GetTrainers() => Query("SELECT id, name, hourly_fee FROM studio.trainers ORDER BY id", ReadTrainer);
    public Trainer? GetTrainer(int id) => Query("SELECT id, name, hourly_fee FROM studio.trainers WHERE id = @id",
        ReadTrainer, ("id", id)).SingleOrDefault();
    public void UpdateTrainer(Trainer trainer) => Update("UPDATE studio.trainers SET hourly_fee = @fee WHERE id = @id",
        ("fee", trainer.HourlyFee), ("id", trainer.Id));
    public IReadOnlyList<LessonType> GetLessonTypes() => Query("SELECT id, name FROM studio.lesson_types ORDER BY id",
        row => new LessonType(row.GetInt32(0), row.GetString(1)));

    // Ders programı
    public IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null)
    {
        var sql = "SELECT id, session_date, start_time, lesson_type_id, room_id, trainer_id FROM studio.sessions WHERE true";
        var parameters = new List<(string, object)>();
        if (date.HasValue) { sql += " AND session_date = @date"; parameters.Add(("date", date.Value)); }
        if (roomId.HasValue) { sql += " AND room_id = @room"; parameters.Add(("room", roomId.Value)); }
        return Query(sql + " ORDER BY session_date, start_time, id", ReadSession, parameters.ToArray());
    }
    public Session? GetSession(int id) => Query("""
        SELECT id, session_date, start_time, lesson_type_id, room_id, trainer_id
        FROM studio.sessions WHERE id = @id
        """, ReadSession, ("id", id)).SingleOrDefault();
    public Session AddSession(Session session) => Query("""
        INSERT INTO studio.sessions (session_date, start_time, lesson_type_id, room_id, trainer_id)
        VALUES (@date, @time, @lesson, @room, @trainer)
        RETURNING id, session_date, start_time, lesson_type_id, room_id, trainer_id
        """, ReadSession, ("date", session.Date), ("time", session.Time), ("lesson", session.LessonTypeId),
        ("room", session.RoomId), ("trainer", session.TrainerId)).Single();
    public void UpdateSession(Session session) => Update("""
        UPDATE studio.sessions SET session_date = @date, start_time = @time,
        lesson_type_id = @lesson, room_id = @room, trainer_id = @trainer WHERE id = @id
        """, ("date", session.Date), ("time", session.Time), ("lesson", session.LessonTypeId),
        ("room", session.RoomId), ("trainer", session.TrainerId), ("id", session.Id));

    // Üye ve aylık aidat tutarı
    public IReadOnlyList<Member> GetMembers() => Query("SELECT id, name, monthly_fee FROM studio.members WHERE deleted_at IS NULL ORDER BY id", ReadMember);
    public Member? GetMember(int id) => Query("SELECT id, name, monthly_fee FROM studio.members WHERE id = @id AND deleted_at IS NULL",
        ReadMember, ("id", id)).SingleOrDefault();
    public Member AddMember(string name) => Query("""
        INSERT INTO studio.members (name, monthly_fee) VALUES (@name, 0)
        RETURNING id, name, monthly_fee
        """, ReadMember, ("name", name)).Single();
    public void UpdateMemberName(int id, string name) => Update("UPDATE studio.members SET name = @name WHERE id = @id AND deleted_at IS NULL",
        ("name", name), ("id", id));
    public void UpdateMonthlyFee(int id, decimal amount) => Update("UPDATE studio.members SET monthly_fee = @amount WHERE id = @id AND deleted_at IS NULL",
        ("amount", amount), ("id", id));

    public (Member Member, int CancelledBookings) DeleteMember(int id, DateOnly today) => InTransaction((connection, transaction) =>
    {
        // Üye satırı kilitlenir: silme sırasında aynı üyeye yeni rezervasyon veya ödeme eklenemez.
        var member = QueryIn(connection, transaction,
            "SELECT id, name, monthly_fee FROM studio.members WHERE id = @id AND deleted_at IS NULL FOR UPDATE",
            ReadMember, ("id", id)).SingleOrDefault() ?? throw new KeyNotFoundException("Üye bulunamadı; zaten silinmiş olabilir.");
        // Bugün ve sonrasındaki rezervasyonlar iptal edilir: yer açılır, paket dersi iade olur. Geçmiş katılım kalır.
        var cancelled = QueryIn(connection, transaction, """
            DELETE FROM studio.bookings b USING studio.sessions s
            WHERE b.session_id = s.id AND b.member_id = @id AND s.session_date >= @today
            RETURNING b.id
            """, row => row.GetInt32(0), ("id", id), ("today", today)).Count;
        ExecuteIn(connection, transaction, "UPDATE studio.members SET deleted_at = @now WHERE id = @id",
            ("now", DateTimeOffset.UtcNow), ("id", id));
        return (member, cancelled);
    });

    // Üye ders kayıtları
    public IReadOnlyList<Enrollment> GetEnrollments(int memberId) => Query("""
        SELECT member_id, lesson_type_id FROM studio.enrollments WHERE member_id = @id ORDER BY lesson_type_id
        """, row => new Enrollment(row.GetInt32(0), row.GetInt32(1)), ("id", memberId));

    public void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds)
    {
        using var connection = dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        // Aynı üyenin iki eşzamanlı değişikliği birbirinin derslerini karıştırmaz.
        using var memberLock = new NpgsqlCommand("SELECT id FROM studio.members WHERE id = @id AND deleted_at IS NULL FOR UPDATE", connection, transaction);
        memberLock.Parameters.AddWithValue("id", memberId);
        if (memberLock.ExecuteScalar() is null) throw new KeyNotFoundException("Üye bulunamadı.");
        using var delete = new NpgsqlCommand("DELETE FROM studio.enrollments WHERE member_id = @id", connection, transaction);
        delete.Parameters.AddWithValue("id", memberId);
        delete.ExecuteNonQuery();
        foreach (var lessonId in lessonTypeIds)
        {
            using var insert = new NpgsqlCommand("INSERT INTO studio.enrollments (member_id, lesson_type_id) VALUES (@member, @lesson)", connection, transaction);
            insert.Parameters.AddWithValue("member", memberId);
            insert.Parameters.AddWithValue("lesson", lessonId);
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    // Aylık ödeme kayıtları
    public MembershipDue? GetDue(int memberId, string period) => Query("""
        SELECT member_id, period, amount, is_paid FROM studio.membership_dues
        WHERE member_id = @id AND period = @period
        """, row => new MembershipDue(row.GetInt32(0), row.GetString(1), row.GetDecimal(2), row.GetBoolean(3)),
        ("id", memberId), ("period", period)).SingleOrDefault();
    public void SaveDue(MembershipDue due) => Update("""
        INSERT INTO studio.membership_dues (member_id, period, amount, is_paid) VALUES (@id, @period, @amount, @paid)
        ON CONFLICT (member_id, period) DO UPDATE SET amount = EXCLUDED.amount, is_paid = EXCLUDED.is_paid
        """, ("id", due.MemberId), ("period", due.Period), ("amount", due.Amount), ("paid", due.IsPaid));

    // Salon kapasitesi
    public void UpdateRoomCapacity(int roomId, int capacity) => Update("UPDATE studio.rooms SET capacity = @capacity WHERE id = @id",
        ("capacity", capacity), ("id", roomId));

    // Oturum katılımcıları
    private const string BookingColumns = "id, session_id, member_id, member_package_id, created_at";
    public IReadOnlyList<Booking> GetBookings(IReadOnlyCollection<int> sessionIds) => Query(
        $"SELECT {BookingColumns} FROM studio.bookings WHERE session_id = ANY(@ids) ORDER BY id",
        ReadBooking, ("ids", sessionIds.ToArray()));
    public IReadOnlyList<Booking> GetBookingsForPackages(IReadOnlyCollection<int> memberPackageIds) => Query(
        $"SELECT {BookingColumns} FROM studio.bookings WHERE member_package_id = ANY(@ids)",
        ReadBooking, ("ids", memberPackageIds.ToArray()));

    public Booking AddBooking(int sessionId, int memberId) => InTransaction((connection, transaction) =>
    {
        // Oturum satırı kilitlenir: aynı oturuma eşzamanlı iki kayıt son boş yeri birlikte alamaz.
        var session = QueryIn(connection, transaction, """
            SELECT s.session_date, r.capacity FROM studio.sessions s JOIN studio.rooms r ON r.id = s.room_id
            WHERE s.id = @id FOR UPDATE OF s
            """, row => (Date: row.GetFieldValue<DateOnly>(0), Capacity: row.GetInt32(1)), ("id", sessionId)).SingleOrDefault();
        if (session == default) throw new KeyNotFoundException("Oturum bulunamadı.");
        // Üye satırı kilitlenir: aynı paketin son dersi iki oturuma birden düşülemez.
        var memberName = QueryIn(connection, transaction, "SELECT name FROM studio.members WHERE id = @id AND deleted_at IS NULL FOR UPDATE",
            row => row.GetString(0), ("id", memberId)).SingleOrDefault() ?? throw new KeyNotFoundException("Üye bulunamadı.");
        var (total, mine) = QueryIn(connection, transaction, """
            SELECT count(*)::int, count(*) FILTER (WHERE member_id = @member)::int FROM studio.bookings WHERE session_id = @session
            """, row => (row.GetInt32(0), row.GetInt32(1)), ("session", sessionId), ("member", memberId)).Single();
        if (mine > 0) throw new ConflictException($"{memberName} bu oturuma zaten kayıtlı.");
        if (total >= session.Capacity) throw new ConflictException("Oturum dolu. Salon kapasitesini artırabilir veya başka bir oturum seçebilirsiniz.");
        // PackageRules.ChooseUsable ile aynı kural: tarihte geçerli, dersi kalan, bitişi en yakın paket.
        var packageId = QueryIn(connection, transaction, """
            SELECT mp.id FROM studio.member_packages mp
            WHERE mp.member_id = @member AND mp.start_date <= @date AND @date <= mp.end_date
              AND (SELECT count(*) FROM studio.bookings b WHERE b.member_package_id = mp.id) < mp.lesson_count
            ORDER BY mp.end_date, mp.id LIMIT 1
            """, row => (int?)row.GetInt32(0), ("member", memberId), ("date", session.Date)).SingleOrDefault();
        return QueryIn(connection, transaction, $"""
            INSERT INTO studio.bookings (session_id, member_id, member_package_id, created_at)
            VALUES (@session, @member, @package, @created) RETURNING {BookingColumns}
            """, ReadBooking, ("session", sessionId), ("member", memberId),
            ("package", (object?)packageId ?? DBNull.Value), ("created", DateTimeOffset.UtcNow)).Single();
    });

    public Booking CancelBooking(int bookingId) => Query(
        $"DELETE FROM studio.bookings WHERE id = @id RETURNING {BookingColumns}", ReadBooking, ("id", bookingId))
        .SingleOrDefault() ?? throw new KeyNotFoundException("Rezervasyon bulunamadı; liste yenilenmiş olabilir.");

    // Paketler
    private const string PackageColumns = "id, name, lesson_count, price, validity_days, active";
    public IReadOnlyList<Package> GetPackages() => Query($"SELECT {PackageColumns} FROM studio.packages ORDER BY id", ReadPackage);
    public Package? GetPackage(int id) => Query($"SELECT {PackageColumns} FROM studio.packages WHERE id = @id",
        ReadPackage, ("id", id)).SingleOrDefault();
    public Package AddPackage(Package package) => Query($"""
        INSERT INTO studio.packages (name, lesson_count, price, validity_days, active)
        VALUES (@name, @lessons, @price, @days, @active) RETURNING {PackageColumns}
        """, ReadPackage, ("name", package.Name), ("lessons", package.LessonCount), ("price", package.Price),
        ("days", package.ValidityDays), ("active", package.Active)).Single();
    public void UpdatePackage(Package package) => Update("""
        UPDATE studio.packages SET name = @name, lesson_count = @lessons, price = @price, validity_days = @days, active = @active
        WHERE id = @id
        """, ("name", package.Name), ("lessons", package.LessonCount), ("price", package.Price),
        ("days", package.ValidityDays), ("active", package.Active), ("id", package.Id));

    private const string MemberPackageColumns = "id, member_id, package_id, name, lesson_count, price, start_date, end_date, invoice_id, created_at";
    public IReadOnlyList<MemberPackage> GetMemberPackages(int memberId) => Query(
        $"SELECT {MemberPackageColumns} FROM studio.member_packages WHERE member_id = @id ORDER BY start_date DESC, id DESC",
        ReadMemberPackage, ("id", memberId));
    public IReadOnlyList<MemberPackage> GetMemberPackagesByIds(IReadOnlyCollection<int> ids) => Query(
        $"SELECT {MemberPackageColumns} FROM studio.member_packages WHERE id = ANY(@ids)", ReadMemberPackage, ("ids", ids.ToArray()));

    // Ödeme ve fatura
    public SaleResult RecordSale(Sale sale) => InTransaction((connection, transaction) =>
    {
        // Üye satırı kilitlenir: aynı aidat iki eşzamanlı ödemeyle iki kez tahsil edilmez.
        if (QueryIn(connection, transaction, "SELECT id FROM studio.members WHERE id = @id AND deleted_at IS NULL FOR UPDATE",
                row => row.GetInt32(0), ("id", sale.Member.Id)).Count == 0)
            throw new KeyNotFoundException("Üye bulunamadı.");
        if (sale.DuePeriod is string period)
        {
            var paid = QueryIn(connection, transaction, """
                SELECT is_paid FROM studio.membership_dues WHERE member_id = @id AND period = @period FOR UPDATE
                """, row => row.GetBoolean(0), ("id", sale.Member.Id), ("period", period)).SingleOrDefault();
            if (paid) throw new ConflictException($"{period} dönemi aidatı zaten ödenmiş.");
            ExecuteIn(connection, transaction, """
                INSERT INTO studio.membership_dues (member_id, period, amount, is_paid) VALUES (@id, @period, @amount, true)
                ON CONFLICT (member_id, period) DO UPDATE SET amount = EXCLUDED.amount, is_paid = true
                """, ("id", sale.Member.Id), ("period", period), ("amount", sale.Total));
        }
        var p = sale.Payment;
        var payment = QueryIn(connection, transaction, """
            INSERT INTO studio.payments (member_id, amount, brand, last4, holder, auth_code, is_demo, created_at)
            VALUES (@member, @amount, @brand, @last4, @holder, @auth, @demo, @created)
            RETURNING id, member_id, amount, brand, last4, holder, auth_code, is_demo, created_at
            """, ReadPayment, ("member", sale.Member.Id), ("amount", p.Amount), ("brand", p.Brand), ("last4", p.Last4),
            ("holder", p.Holder), ("auth", p.AuthCode), ("demo", p.IsDemo), ("created", p.CreatedAt)).Single();
        var sequence = QueryIn(connection, transaction, """
            INSERT INTO studio.invoice_sequences (year, last_number) VALUES (@year, 1)
            ON CONFLICT (year) DO UPDATE SET last_number = studio.invoice_sequences.last_number + 1
            RETURNING last_number
            """, row => row.GetInt32(0), ("year", sale.InvoiceYear)).Single();
        var number = PackageRules.InvoiceNumber(sale.InvoicePrefix, sale.InvoiceYear, sequence);
        var invoiceId = QueryIn(connection, transaction, """
            INSERT INTO studio.invoices (number, issued_at, member_id, member_name, net, vat, total, vat_rate, payment_id)
            VALUES (@number, @issued, @member, @name, @net, @vat, @total, @rate, @payment) RETURNING id
            """, row => row.GetInt32(0), ("number", number), ("issued", payment.CreatedAt), ("member", sale.Member.Id),
            ("name", sale.Member.Name), ("net", sale.Net), ("vat", sale.Vat), ("total", sale.Total), ("rate", sale.VatRate),
            ("payment", payment.Id)).Single();
        var item = sale.Item;
        ExecuteIn(connection, transaction, """
            INSERT INTO studio.invoice_items (invoice_id, position, kind, ref, description, quantity, unit_price)
            VALUES (@invoice, 1, @kind, @ref, @description, @quantity, @price)
            """, ("invoice", invoiceId), ("kind", item.Kind), ("ref", item.Ref), ("description", item.Description),
            ("quantity", item.Quantity), ("price", item.UnitPrice));
        MemberPackage? granted = null;
        if (sale.Package is Package package && sale.PackageStart is DateOnly start)
        {
            granted = QueryIn(connection, transaction, $"""
                INSERT INTO studio.member_packages (member_id, package_id, name, lesson_count, price, start_date, end_date, invoice_id, created_at)
                VALUES (@member, @package, @name, @lessons, @price, @start, @end, @invoice, @created) RETURNING {MemberPackageColumns}
                """, ReadMemberPackage, ("member", sale.Member.Id), ("package", package.Id), ("name", package.Name),
                ("lessons", package.LessonCount), ("price", package.Price), ("start", start),
                ("end", start.AddDays(package.ValidityDays - 1)), ("invoice", invoiceId), ("created", payment.CreatedAt)).Single();
        }
        var invoice = new Invoice(invoiceId, number, payment.CreatedAt, sale.Member.Id, sale.Member.Name, sale.Net, sale.Vat,
            sale.Total, sale.VatRate, payment.Id, [item]);
        return new SaleResult(invoice, payment, granted);
    });

    private const string InvoiceColumns = "id, number, issued_at, member_id, member_name, net, vat, total, vat_rate, payment_id";
    public IReadOnlyList<Invoice> GetInvoices(int? memberId) => WithItems(memberId is int id
        ? Query($"SELECT {InvoiceColumns} FROM studio.invoices WHERE member_id = @id ORDER BY issued_at DESC, id DESC", ReadInvoiceHeader, ("id", id))
        : Query($"SELECT {InvoiceColumns} FROM studio.invoices ORDER BY issued_at DESC, id DESC", ReadInvoiceHeader));
    public Invoice? GetInvoice(int id) => WithItems(Query($"SELECT {InvoiceColumns} FROM studio.invoices WHERE id = @id",
        ReadInvoiceHeader, ("id", id))).SingleOrDefault();
    public Payment? GetPayment(int id) => Query("""
        SELECT id, member_id, amount, brand, last4, holder, auth_code, is_demo, created_at FROM studio.payments WHERE id = @id
        """, ReadPayment, ("id", id)).SingleOrDefault();

    private List<Invoice> WithItems(List<Invoice> invoices)
    {
        if (invoices.Count == 0) return invoices;
        var items = Query("""
            SELECT invoice_id, kind, ref, description, quantity, unit_price FROM studio.invoice_items
            WHERE invoice_id = ANY(@ids) ORDER BY invoice_id, position
            """, row => (InvoiceId: row.GetInt32(0), Item: new InvoiceItem(row.GetString(1), row.GetString(2), row.GetString(3),
                row.GetInt32(4), row.GetDecimal(5))), ("ids", invoices.Select(x => x.Id).ToArray()))
            .GroupBy(x => x.InvoiceId).ToDictionary(x => x.Key, x => (IReadOnlyList<InvoiceItem>)x.Select(y => y.Item).ToArray());
        return invoices.Select(x => x with { Items = items.GetValueOrDefault(x.Id, []) }).ToList();
    }

    private T InTransaction<T>(Func<NpgsqlConnection, NpgsqlTransaction, T> work)
    {
        using var connection = dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();
        var result = work(connection, transaction);
        transaction.Commit();
        return result;
    }
    private static List<T> QueryIn<T>(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql,
        Func<NpgsqlDataReader, T> map, params (string Name, object Value)[] parameters)
    {
        using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        using var reader = command.ExecuteReader();
        var results = new List<T>();
        while (reader.Read()) results.Add(map(reader));
        return results;
    }
    private static void ExecuteIn(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql,
        params (string Name, object Value)[] parameters)
    {
        using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        command.ExecuteNonQuery();
    }
    private static Booking ReadBooking(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetInt32(1), row.GetInt32(2),
        row.IsDBNull(3) ? null : row.GetInt32(3), row.GetFieldValue<DateTimeOffset>(4));
    private static Package ReadPackage(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetInt32(2),
        row.GetDecimal(3), row.GetInt32(4), row.GetBoolean(5));
    private static MemberPackage ReadMemberPackage(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetInt32(1), row.GetInt32(2),
        row.GetString(3), row.GetInt32(4), row.GetDecimal(5), row.GetFieldValue<DateOnly>(6), row.GetFieldValue<DateOnly>(7),
        row.IsDBNull(8) ? null : row.GetInt32(8), row.GetFieldValue<DateTimeOffset>(9));
    private static Payment ReadPayment(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetInt32(1), row.GetDecimal(2),
        row.GetString(3), row.GetString(4), row.GetString(5), row.GetString(6), row.GetBoolean(7), row.GetFieldValue<DateTimeOffset>(8));
    private static Invoice ReadInvoiceHeader(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1),
        row.GetFieldValue<DateTimeOffset>(2), row.GetInt32(3), row.GetString(4), row.GetDecimal(5), row.GetDecimal(6),
        row.GetDecimal(7), row.GetDecimal(8), row.GetInt32(9), []);

    private List<T> Query<T>(string sql, Func<NpgsqlDataReader, T> map, params (string Name, object Value)[] parameters)
    {
        using var command = CreateCommand(sql, parameters);
        using var reader = command.ExecuteReader();
        var results = new List<T>();
        while (reader.Read()) results.Add(map(reader));
        return results;
    }
    private void Update(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = CreateCommand(sql, parameters);
        if (command.ExecuteNonQuery() == 0) throw new KeyNotFoundException("Kayıt bulunamadı.");
    }
    private NpgsqlCommand CreateCommand(string sql, (string Name, object Value)[] parameters)
    {
        var command = dataSource.CreateCommand(sql);
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        return command;
    }
    private static Trainer ReadTrainer(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetDecimal(2));
    private static Member ReadMember(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetString(1), row.GetDecimal(2));
    private static Session ReadSession(NpgsqlDataReader row) => new(row.GetInt32(0), row.GetFieldValue<DateOnly>(1),
        row.GetFieldValue<TimeOnly>(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5));
}
