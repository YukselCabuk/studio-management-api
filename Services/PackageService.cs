using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Paket tanımlarını doğrular; üyelerin paketlerini kalan ders hakkı ve durumuyla birlikte döndürür.
public class PackageService(IStudioRepository repository, MemberService members, StudioClock clock)
{
    public IReadOnlyList<PackageDto> GetPackages() => repository.GetPackages().Select(ToDto).ToArray();

    public PackageDto Create(PackageRequest request) => ToDto(repository.AddPackage(Validate(0, request)));

    public PackageDto Update(int id, PackageRequest request)
    {
        if (repository.GetPackage(id) is null) throw new KeyNotFoundException("Paket bulunamadı.");
        var package = Validate(id, request);
        repository.UpdatePackage(package);
        return ToDto(package);
    }

    public IReadOnlyList<MemberPackageDto> GetMemberPackages(int memberId)
    {
        var member = members.GetRequiredMember(memberId);
        return ToDtos(repository.GetMemberPackages(memberId), member.Name, clock.Today);
    }

    public UsablePackageDto GetUsable(int memberId, DateOnly? date)
    {
        var member = members.GetRequiredMember(memberId);
        var day = date ?? clock.Today;
        var packages = repository.GetMemberPackages(memberId);
        var used = UsedCounts(packages);
        var usable = PackageRules.ChooseUsable(packages, id => used.GetValueOrDefault(id), day);
        return new UsablePackageDto(usable is null ? null : ToDto(usable, member.Name, used.GetValueOrDefault(usable.Id), day));
    }

    internal MemberPackageDto ToDto(MemberPackage package, string memberName) =>
        ToDto(package, memberName, UsedCounts([package]).GetValueOrDefault(package.Id), clock.Today);

    private IReadOnlyList<MemberPackageDto> ToDtos(IReadOnlyList<MemberPackage> packages, string memberName, DateOnly today)
    {
        var used = UsedCounts(packages);
        return packages.Select(x => ToDto(x, memberName, used.GetValueOrDefault(x.Id), today)).ToArray();
    }

    private Dictionary<int, int> UsedCounts(IReadOnlyList<MemberPackage> packages) => packages.Count == 0 ? [] :
        repository.GetBookingsForPackages(packages.Select(x => x.Id).ToArray())
            .GroupBy(x => x.MemberPackageId!.Value).ToDictionary(x => x.Key, x => x.Count());

    private static MemberPackageDto ToDto(MemberPackage x, string memberName, int used, DateOnly today) =>
        new(x.Id, x.MemberId, memberName, x.PackageId, x.Name, x.LessonCount, x.Price, x.StartDate, x.EndDate,
            x.InvoiceId, x.CreatedAt, used, Math.Max(x.LessonCount - used, 0), PackageRules.Status(x, used, today));

    private static PackageDto ToDto(Package x) => new(x.Id, x.Name, x.LessonCount, x.Price, x.ValidityDays, x.Active);

    private static Package Validate(int id, PackageRequest request)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length < 2 || name.Length > 100) throw new ValidationException("Paket adı 2-100 karakter olmalıdır.");
        var lessons = request.LessonCount ?? 0;
        if (lessons < 1 || lessons > 500) throw new ValidationException("Ders sayısı 1 ile 500 arasında olmalıdır.");
        var days = request.ValidityDays ?? 0;
        if (days < 1 || days > 730) throw new ValidationException("Geçerlilik süresi 1 ile 730 gün arasında olmalıdır.");
        return new Package(id, name, lessons, InputRules.Money(request.Price, "Fiyat"), days, request.Active);
    }
}
