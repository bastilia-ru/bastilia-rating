namespace Bastilia.Rating.Tests;

internal sealed class FakeMemberRepository(
    BastiliaMember? member = null, long? chatIdToThrow = null, IReadOnlyCollection<BastiliaMember>? allMembers = null) : IBastiliaMemberRepository
{
    public Task<BastiliaMember?> GetByIdAsync(UserIdentification userId) => Task.FromResult(member);

    public Task<BastiliaMember?> GetBySlugAsync(string slug) => Task.FromResult(member?.Slug == slug ? member : null);

    public Task<BastiliaMember?> GetByTelegramChatIdAsync(TelegramChatId chatId)
        => chatIdToThrow is not null && chatId.Value == chatIdToThrow
            ? throw new InvalidOperationException("member lookup failed")
            : Task.FromResult(member);

    public Task<IReadOnlyCollection<BastiliaMember>> GetAllAsync() => Task.FromResult(allMembers ?? throw new NotImplementedException());

    public Task<IReadOnlyCollection<BastiliaMember>> GetActualAsync() => throw new NotImplementedException();
    public Task<IReadOnlyCollection<ActiveUserTelegramInfo>> GetActiveUsersWithTelegramAsync() => throw new NotImplementedException();

    public Task<IReadOnlyCollection<MemberHistoryItem>> GetMembersHistory() => throw new NotImplementedException();

    public Task<IReadOnlyCollection<BastiliaCalendarItem>> GetMemberCalendarFor(int year) => throw new NotImplementedException();
}
