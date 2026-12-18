using System.Globalization;
using PWR.Gameplay.CompanyRelationships;
using PWR.Gameplay.CommercialPartnerships;

namespace PWR.Gameplay.Decisions;

// Adapters for already existing payloads. Actionability must be supplied from the authoritative
// source workflow, not assumed merely because a proposal or incident payload exists.
// These source labels are logical routing keys, not persisted lookup IDs/table instructions.
public static class DecisionSourceRules
{
    private static string Origin(int id)=>id>0?id.ToString(CultureInfo.InvariantCulture):
        throw new ArgumentOutOfRangeException(nameof(id));
    public static DecisionCandidate Relationship(RelationshipProposal proposal,int respondingCompanyUID,
        bool responseActuallyRequiresAction,bool outstanding,string subject,string description)
    {
        if(proposal.ProposerUID<=0||proposal.RecipientUID<=0||proposal.ProposerUID==proposal.RecipientUID||
            respondingCompanyUID!=proposal.ProposerUID&&respondingCompanyUID!=proposal.RecipientUID)
            throw new ArgumentException("Response must belong to a party to the original proposal.");
        return new(new("CompanyRelationship",Origin(proposal.DecisionUID)),null,respondingCompanyUID,
            DecisionWorkflow.Delayed,responseActuallyRequiresAction,responseActuallyRequiresAction,outstanding,
            subject,description,"Company Relationships");
    }
    public static DecisionCandidate Sponsorship(SponsorshipDecisionRequest request,bool finalResponseRequiresAction,
        bool outstanding,string subject,string description)=>
        new(new("Sponsorship",Origin(request.DecisionUID)),null,request.Proposal.CompanyUID,
            DecisionWorkflow.Delayed,finalResponseRequiresAction,finalResponseRequiresAction,outstanding,
            subject,description,"Sponsorships");
    // No automatic failed-test generation or disciplinary decision here; use actual confirmed
    // incident/result and the existing management authority/response requirements.
    public static DecisionCandidate Backstage(string actualIncidentOrPendingResponseOrigin,int companyUID,
        bool actualOccurrence,bool mandatoryPlayerIntervention,bool outstanding,string subject,string description)=>
        new(new("BackstageIncident",actualIncidentOrPendingResponseOrigin),null,companyUID,DecisionWorkflow.Exceptional,
            actualOccurrence,mandatoryPlayerIntervention,outstanding,subject,description,"Backstage Incident");
}
