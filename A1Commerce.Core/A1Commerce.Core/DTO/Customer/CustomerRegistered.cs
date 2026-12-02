namespace A1Commerce.Core.DTO
{
    public class CustomerRegistered
    {
        public bool EmailVerificationRequired { get; set; }
        public CustomerSession? Session { get; set; }
    }
}
