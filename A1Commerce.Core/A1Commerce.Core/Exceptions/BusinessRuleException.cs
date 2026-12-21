namespace A1Commerce.Core.Exceptions
{
    public class BusinessRuleException : AppException
    {
        public BusinessRuleException(string message, IDictionary<string, string[]>? errors = null)
            : base(message, 422, errors)
        {
        }

        public static BusinessRuleException ForField(string field, string message)
        {
            return new BusinessRuleException(message, new Dictionary<string, string[]> { [field] = new[] { message } });
        }
    }
}
