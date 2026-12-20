using StockFlow.Payments.Domain;
using StockFlow.Payments.Domain.Payments;
using StockFlow.SharedKernel.Ids;
using static StockFlow.Payments.UnitTests.TestData;

namespace StockFlow.Payments.UnitTests.Domain;

public sealed class PaymentTests
{
    private static Payment NewPayment() => Payment.Start(OrderId.New(), CustomerId.New(), Eur(100m), Now);

    [Fact]
    public void A_new_payment_is_pending_and_has_no_attempts()
    {
        var payment = NewPayment();

        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.Empty(payment.Attempts);
        Assert.Null(payment.CompletedAt);
        Assert.Equal(Eur(100m), payment.Amount);
    }

    [Fact]
    public void A_payment_of_nothing_is_a_bug()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Payment.Start(OrderId.New(), CustomerId.New(), Eur(0m), Now));
    }

    [Fact]
    public void A_successful_attempt_completes_the_payment()
    {
        var payment = NewPayment();
        var later = Now.AddMinutes(2);

        var attempt = payment.RecordSucceededAttempt(new IdempotencyKey("key-1"), later);

        Assert.Equal(PaymentAttemptStatus.Succeeded, attempt.Status);
        Assert.Null(attempt.FailureReason);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(later, payment.CompletedAt);
    }

    [Fact]
    public void A_successful_attempt_raises_PaymentSucceeded_for_the_outbox()
    {
        var payment = NewPayment();
        var later = Now.AddMinutes(2);

        payment.RecordSucceededAttempt(new IdempotencyKey("key-1"), later);

        var succeeded = Assert.IsType<PaymentSucceeded>(Assert.Single(payment.DomainEvents));
        Assert.Equal(new PaymentSucceeded(payment.Id, payment.OrderId, payment.CustomerId, Eur(100m), later), succeeded);
    }

    [Fact]
    public void A_failed_attempt_raises_nothing()
    {
        var payment = NewPayment();

        payment.RecordFailedAttempt(new IdempotencyKey("key-1"), "The card was declined.", Now);

        Assert.Empty(payment.DomainEvents);
    }

    [Fact]
    public void A_failed_attempt_keeps_the_payment_pending_so_the_customer_can_try_again()
    {
        var payment = NewPayment();

        var attempt = payment.RecordFailedAttempt(new IdempotencyKey("key-1"), "  The card was declined.  ", Now);

        Assert.Equal(PaymentAttemptStatus.Failed, attempt.Status);
        Assert.Equal("The card was declined.", attempt.FailureReason);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.True(payment.CheckNewAttemptAllowed().IsSuccess);
    }

    [Fact]
    public void Several_failed_attempts_and_then_a_success_are_allowed()
    {
        var payment = NewPayment();

        payment.RecordFailedAttempt(new IdempotencyKey("key-1"), "Declined.", Now);
        payment.RecordFailedAttempt(new IdempotencyKey("key-2"), "Declined.", Now);
        payment.RecordSucceededAttempt(new IdempotencyKey("key-3"), Now);

        Assert.Equal(3, payment.Attempts.Count);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
    }

    [Fact]
    public void Once_paid_no_new_attempt_is_allowed()
    {
        var payment = NewPayment();
        payment.RecordSucceededAttempt(new IdempotencyKey("key-1"), Now);

        var allowed = payment.CheckNewAttemptAllowed();

        Assert.Equal(PaymentsErrors.AlreadyPaid, allowed.Error);
    }

    [Fact]
    public void Recording_an_attempt_after_success_is_a_bug()
    {
        var payment = NewPayment();
        payment.RecordSucceededAttempt(new IdempotencyKey("key-1"), Now);

        Assert.Throws<InvalidOperationException>(() => payment.RecordFailedAttempt(new IdempotencyKey("key-2"), "Declined.", Now));
    }

    [Fact]
    public void Using_a_key_twice_in_one_payment_is_a_bug()
    {
        var payment = NewPayment();
        payment.RecordFailedAttempt(new IdempotencyKey("key-1"), "Declined.", Now);

        Assert.Throws<InvalidOperationException>(() => payment.RecordFailedAttempt(new IdempotencyKey("key-1"), "Declined.", Now));
    }

    [Fact]
    public void An_attempt_can_be_found_again_by_its_key()
    {
        var payment = NewPayment();
        var recorded = payment.RecordFailedAttempt(new IdempotencyKey("key-1"), "Declined.", Now);

        Assert.Same(recorded, payment.FindAttempt(new IdempotencyKey("key-1")));
        Assert.Null(payment.FindAttempt(new IdempotencyKey("key-2")));
    }

    [Fact]
    public void An_idempotency_key_is_trimmed()
    {
        Assert.Equal(new IdempotencyKey("abc"), new IdempotencyKey("  abc "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_idempotency_key_is_invalid(string? value)
    {
        Assert.False(IdempotencyKey.IsValid(value));
    }

    [Fact]
    public void An_idempotency_key_has_a_maximum_length()
    {
        Assert.True(IdempotencyKey.IsValid(new string('k', IdempotencyKey.MaxLength)));
        Assert.False(IdempotencyKey.IsValid(new string('k', IdempotencyKey.MaxLength + 1)));
    }
}
