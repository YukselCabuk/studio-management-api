using StudioManagement.Models;

namespace StudioManagement.Repositories;

// Veri okumak veya yazmak için hangi metotların kullanılacağını tanımlar.
// Servis aynı metotları çağırır; verinin bellekten mi veritabanından mı geldiğini bilmez.
public interface IStudioRepository
{
    // Depolama durumu: arayüzdeki "veritabanına bağlı / bağlı değil" göstergesi bunları kullanır.
    string StorageName { get; }
    Task<bool> PingAsync(CancellationToken cancellationToken);

    // Salon, eğitmen ve ders türü
    IReadOnlyList<Room> GetRooms();
    IReadOnlyList<Trainer> GetTrainers();
    Trainer? GetTrainer(int id);
    void UpdateTrainer(Trainer trainer);
    IReadOnlyList<LessonType> GetLessonTypes();

    // Ders programı
    IReadOnlyList<Session> GetSessions(DateOnly? date = null, int? roomId = null);
    Session? GetSession(int id);
    Session AddSession(Session session);
    void UpdateSession(Session session);

    // Üye ve aylık aidat tutarı
    IReadOnlyList<Member> GetMembers();
    Member? GetMember(int id);
    Member AddMember(string name);
    void UpdateMemberName(int id, string name);
    // Üyeyi listelerden kaldırır ve bugünden sonraki ders rezervasyonlarını iptal eder.
    // Faturalar, ödemeler ve geçmiş kayıtlar silinmez. Dönen değer: üye ve iptal edilen rezervasyon sayısı.
    (Member Member, int CancelledBookings) DeleteMember(int id, DateOnly today);
    void UpdateMonthlyFee(int id, decimal amount);

    // Üye ders kayıtları
    IReadOnlyList<Enrollment> GetEnrollments(int memberId);
    void ReplaceEnrollments(int memberId, IReadOnlyList<int> lessonTypeIds);

    // Aylık ödeme kayıtları
    MembershipDue? GetDue(int memberId, string period);
    void SaveDue(MembershipDue due);

    // Salon kapasitesi
    void UpdateRoomCapacity(int roomId, int capacity);

    // Oturum katılımcıları (rezervasyon)
    IReadOnlyList<Booking> GetBookings(IReadOnlyCollection<int> sessionIds);
    IReadOnlyList<Booking> GetBookingsForPackages(IReadOnlyCollection<int> memberPackageIds);
    // Tek işlemde: kapasite ve tekrar kontrolü, o tarihte geçerli paketin seçilmesi ve kaydın eklenmesi.
    // Oturum doluysa veya üye zaten kayıtlıysa ConflictException fırlatır.
    Booking AddBooking(int sessionId, int memberId);
    Booking CancelBooking(int bookingId);

    // Paketler
    IReadOnlyList<Package> GetPackages();
    Package? GetPackage(int id);
    Package AddPackage(Package package);
    void UpdatePackage(Package package);
    IReadOnlyList<MemberPackage> GetMemberPackages(int memberId);
    IReadOnlyList<MemberPackage> GetMemberPackagesByIds(IReadOnlyCollection<int> ids);

    // Ödeme ve fatura: ödeme, fatura numarası, fatura, paket tanımı ve aidat işaretlemesi tek işlemde kaydedilir.
    // Aidat bu arada ödenmişse ConflictException fırlatır ve hiçbir şey kaydedilmez.
    SaleResult RecordSale(Sale sale);
    IReadOnlyList<Invoice> GetInvoices(int? memberId);
    Invoice? GetInvoice(int id);
    Payment? GetPayment(int id);
}
