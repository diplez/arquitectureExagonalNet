using FluentValidation;

namespace ArquicExagonal.Application.UseCases.Analytics.Queries.GetProductSalesHistory;

public class GetProductSalesHistoryQueryValidator : AbstractValidator<GetProductSalesHistoryQuery>
{
    public GetProductSalesHistoryQueryValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.From).LessThanOrEqualTo(x => x.To);
    }
}
