using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.Models.People;

namespace HumanOS.EnterpriseEvolution.Organization.Models;

/// <summary>
/// Links one Role Card to one <see cref="OutcomeMetric"/> the business expects
/// this role's change to help produce — a live pointer (OutcomeMetricId), never
/// a copied statement, so if the metric's wording/target changes later the Role
/// Card reflects it automatically. The reviewer picks which of the initiative's
/// approved Success Metrics apply to this specific role from a list/combo;
/// unlike <see cref="RoleCardPersonAssignment"/>, there is no extra state here —
/// this is a pure many-to-many selection.
/// </summary>
public sealed class RoleCardOutcomeMetric
{
    public Guid RoleCardOutcomeMetricId { get; set; }

    public Guid RoleCardId { get; set; }

    public Guid OutcomeMetricId { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid? CreatedByPersonId { get; set; }

    /*
     * Navigation properties
     */

    public RoleCard RoleCard { get; set; } = null!;

    public OutcomeMetric OutcomeMetric { get; set; } = null!;

    public Person? CreatedByPerson { get; set; }
}
