using System.Globalization;

namespace JoinRpg.PrimitiveTypes.Test;

public class BirthdayInYearTests
{
    [Theory]
    [InlineData("1988-02-29", 2028, "2028-02-29")]
    [InlineData("1988-02-29", 2027, "2027-02-28")]
    [InlineData("1988-02-29", 2100, "2100-02-28")]
    [InlineData("1987-02-28", 2028, "2028-02-28")]
    [InlineData("1988-03-01", 2027, "2027-03-01")]
    [InlineData("1990-12-31", 2028, "2028-12-31")]
    public void GetBirthdayInYear_ReturnsExistingDate(string birthDay, int year, string expected)
        => BastiliaMemberRepository.GetBirthdayInYear(DateOnly.Parse(birthDay, CultureInfo.InvariantCulture), year)
            .ShouldBe(DateOnly.Parse(expected, CultureInfo.InvariantCulture));
}
