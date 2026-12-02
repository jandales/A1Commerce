namespace A1Commerce.Core.DTO
{
    public class CustomerOptions
    {
        public const string SectionName = "Customers";

        public bool RequireEmailVerification { get; set; } = false;

        public double VerifyTokenMinutes { get; set; } = 1440;

        public string? VerifyEmailUrl { get; set; }

        public double ResetTokenMinutes { get; set; } = 60;

        public double InviteTokenDays { get; set; } = 7;

        public string? ResetPasswordUrl { get; set; }

        public double AccessTokenMinutes { get; set; } = 15;

        public double RefreshTokenDays { get; set; } = 14;

        public string Audience { get; set; } = "A1Commerce.Customers";
    }
}
