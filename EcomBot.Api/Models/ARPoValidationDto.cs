namespace EcomBot.Api.Models
{
    public class ARPoValidationDto
    {
        public int CaseTypeCode { get; set; }
        public int CareTypeCode { get; set; }
        public int MinLength { get; set; }
        public int MaxLength { get; set; }
        public string? PoPatternText { get; set; }
        public string? ErrorMessageText { get; set; }
    }
}
