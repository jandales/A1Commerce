namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed record PayPalWebhookHeaders(string? TransmissionId, string? TransmissionTime, string? TransmissionSignature, string? CertUrl, string? AuthAlgorithm)
    {
        public bool IsComplete
        {
            get
            {
                return !string.IsNullOrEmpty(TransmissionId)
                    && !string.IsNullOrEmpty(TransmissionTime)
                    && !string.IsNullOrEmpty(TransmissionSignature)
                    && !string.IsNullOrEmpty(CertUrl)
                    && !string.IsNullOrEmpty(AuthAlgorithm);
            }
        }
    }
}
