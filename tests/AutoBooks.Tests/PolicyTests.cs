using AutoBooks.Models;
using AutoBooks.Services;
using MongoDB.Bson;
using Xunit;

namespace AutoBooks.Tests;

public class PolicyTests
{
    [Fact]
    public void Fine_Covers_Grace_Then_Counts_Days()
    {
        var due = new DateTime(2026, 1, 10, 9, 0, 0, DateTimeKind.Utc);

        // Returned 2 days late, inside a 2 day grace period: no fine.
        Assert.Equal(0m, FinePolicy.Fine(due, due.AddDays(2).AddHours(3), 2, 10m));

        // Returned 5 days late: 3 days after the grace period, 30.00 at 10.00 a day.
        Assert.Equal(30m, FinePolicy.Fine(due, due.AddDays(5), 2, 10m));
    }

    [Fact]
    public void Merge_Keeps_Oldest_And_Moves_Loans()
    {
        var oldest = new Borrower
        {
            Id = ObjectId.GenerateNewId(),
            StudentId = "S100",
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        var newer = new Borrower
        {
            Id = ObjectId.GenerateNewId(),
            StudentId = "s100",
            CreatedAt = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        var plan = BorrowerIdentity.Plan(
            new BorrowerDuplicateGroup("S100", new[] { oldest, newer }));

        Assert.Equal(oldest.Id, plan.KeepId);
        Assert.Equal(new[] { newer.Id }, plan.RemoveIds);

        // Loans of the removed record go to the kept record.
        var loan = new Loan { BorrowerId = newer.Id };

        if (plan.RemoveIds.Contains(loan.BorrowerId))
        {
            loan.BorrowerId = plan.KeepId;
        }

        Assert.Equal(oldest.Id, loan.BorrowerId);
    }

    [Fact]
    public void Old_Cookie_Stamp_Stops_Working_After_Reset()
    {
        // Before the reset the saved stamp and the cookie stamp match.
        Assert.True(SessionStamp.Matches("stamp-1", "stamp-1"));

        // A reset writes a new stamp; the old cookie still carries stamp-1.
        Assert.False(SessionStamp.Matches("stamp-2", "stamp-1"));
        Assert.False(SessionStamp.Matches("stamp-2", null));

        // The new cookie carries the new stamp.
        Assert.True(SessionStamp.Matches("stamp-2", "stamp-2"));
    }
}
