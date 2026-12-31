using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Üye profillerini yönetir; oluşturma veya güncellemede üye adını doğrular.
public class MemberService(IStudioRepository repository, StudioClock clock)
{
    // Repository'den gelen üye kayıtlarını, ekrana gereken alanları taşıyan DTO'lara çevirir.
    public IReadOnlyList<MemberDto> GetMembers() => repository.GetMembers().Select(ToDto).ToArray();
    public MemberDto GetById(int id) => ToDto(GetRequiredMember(id));
    public MemberDto Create(MemberRequest request) => ToDto(repository.AddMember(ValidateName(request.Name)));

    public MemberDto Update(int id, MemberRequest request)
    {
        GetRequiredMember(id);
        repository.UpdateMemberName(id, ValidateName(request.Name));
        return GetById(id);
    }

    // Üye kaydı listelerden kalkar; faturaları ve ödemeleri muhasebe için saklanır.
    public DeletedMemberDto Delete(int id)
    {
        var (member, cancelled) = repository.DeleteMember(id, clock.Today);
        return new DeletedMemberDto(member.Id, member.Name, cancelled);
    }

    internal Member GetRequiredMember(int id) => repository.GetMember(id) ?? throw new KeyNotFoundException("Üye bulunamadı.");
    private static MemberDto ToDto(Member member) => new(member.Id, member.Name);

    private static string ValidateName(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length < 2 || trimmed.Length > 100)
            throw new ValidationException("Üye adı boş olamaz; 2-100 karakter olmalıdır.");
        // char.IsDigit her yazı sistemindeki rakamları yakalar; arayüzdeki \p{Nd} kuralıyla aynıdır.
        if (trimmed.Any(char.IsDigit))
            throw new ValidationException("Üye adı rakam içeremez.");
        return trimmed;
    }
}
