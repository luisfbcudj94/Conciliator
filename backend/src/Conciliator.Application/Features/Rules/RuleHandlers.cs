using MediatR;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;

namespace Conciliator.Application.Features.Rules;

// --- Get All Rules ---

public record GetRulesQuery : IRequest<List<ReconciliationRule>>;

public class GetRulesQueryHandler : IRequestHandler<GetRulesQuery, List<ReconciliationRule>>
{
    private readonly IRuleRepository _ruleRepo;
    public GetRulesQueryHandler(IRuleRepository ruleRepo) => _ruleRepo = ruleRepo;

    public async Task<List<ReconciliationRule>> Handle(GetRulesQuery request, CancellationToken ct)
        => await _ruleRepo.GetAllAsync(ct);
}

// --- Create Rule ---

public record CreateRuleCommand(ReconciliationRule Rule) : IRequest<ReconciliationRule>;

public class CreateRuleCommandHandler : IRequestHandler<CreateRuleCommand, ReconciliationRule>
{
    private readonly IRuleRepository _ruleRepo;
    public CreateRuleCommandHandler(IRuleRepository ruleRepo) => _ruleRepo = ruleRepo;

    public async Task<ReconciliationRule> Handle(CreateRuleCommand request, CancellationToken ct)
    {
        await _ruleRepo.CreateAsync(request.Rule, ct);
        return request.Rule;
    }
}

// --- Update Rule ---

public record UpdateRuleCommand(ReconciliationRule Rule) : IRequest<ReconciliationRule>;

public class UpdateRuleCommandHandler : IRequestHandler<UpdateRuleCommand, ReconciliationRule>
{
    private readonly IRuleRepository _ruleRepo;
    public UpdateRuleCommandHandler(IRuleRepository ruleRepo) => _ruleRepo = ruleRepo;

    public async Task<ReconciliationRule> Handle(UpdateRuleCommand request, CancellationToken ct)
    {
        await _ruleRepo.UpdateAsync(request.Rule, ct);
        return request.Rule;
    }
}

// --- Delete Rule ---

public record DeleteRuleCommand(string Id) : IRequest<bool>;

public class DeleteRuleCommandHandler : IRequestHandler<DeleteRuleCommand, bool>
{
    private readonly IRuleRepository _ruleRepo;
    public DeleteRuleCommandHandler(IRuleRepository ruleRepo) => _ruleRepo = ruleRepo;

    public async Task<bool> Handle(DeleteRuleCommand request, CancellationToken ct)
    {
        await _ruleRepo.DeleteAsync(request.Id, ct);
        return true;
    }
}
