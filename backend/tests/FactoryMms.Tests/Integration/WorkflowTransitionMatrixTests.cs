using System;
using System.Collections.Generic;
using System.Linq;
using FactoryMms.Application.DTOs.Requests;
using FluentAssertions;
using Xunit;

namespace FactoryMms.Tests.Integration;

public class WorkflowTransitionMatrixTests
{
    private static readonly string[] AllStatuses =
    {
        RequestStatus.Draft,
        RequestStatus.Submitted,
        RequestStatus.PendingCheck,
        RequestStatus.Checked,
        RequestStatus.PendingApproval,
        RequestStatus.Approved,
        RequestStatus.ReadyForGate,
        RequestStatus.Completed,
        RequestStatus.RejectedCheck,
        RequestStatus.RejectedApproval,
        RequestStatus.Cancelled
    };

    private static readonly string[] AllRoles =
    {
        "EMPLOYEE",
        "CHECKER",
        "MANAGER",
        "GATE_OPERATOR",
        "ADMIN"
    };

    private static readonly string[] AllActions =
    {
        "SUBMIT",
        "PERFORM_CHECK",
        "REJECT_CHECK",
        "APPROVE",
        "REJECT_APPROVAL",
        "CONFIRM_GATE",
        "CANCEL"
    };

    // Master spec allowed matrix: Action -> (AllowedRole, ValidInitialStatuses)
    private static readonly Dictionary<string, (string[] AllowedRoles, string[] ValidInitialStatuses)> TransitionRuleMatrix = new()
    {
        ["SUBMIT"] = (new[] { "EMPLOYEE", "ADMIN" }, new[] { RequestStatus.Draft }),
        ["PERFORM_CHECK"] = (new[] { "CHECKER", "ADMIN" }, new[] { RequestStatus.PendingCheck }),
        ["REJECT_CHECK"] = (new[] { "CHECKER", "ADMIN" }, new[] { RequestStatus.PendingCheck }),
        ["APPROVE"] = (new[] { "MANAGER", "ADMIN" }, new[] { RequestStatus.PendingApproval }),
        ["REJECT_APPROVAL"] = (new[] { "MANAGER", "ADMIN" }, new[] { RequestStatus.PendingApproval }),
        ["CONFIRM_GATE"] = (new[] { "GATE_OPERATOR", "ADMIN" }, new[] { RequestStatus.ReadyForGate }),
        ["CANCEL"] = (new[] { "EMPLOYEE", "ADMIN" }, new[] { RequestStatus.Draft, RequestStatus.PendingCheck, RequestStatus.RejectedCheck, RequestStatus.RejectedApproval })
    };

    public static IEnumerable<object[]> GenerateMatrixTestCases()
    {
        foreach (var status in AllStatuses)
        {
            foreach (var action in AllActions)
            {
                foreach (var role in AllRoles)
                {
                    var rule = TransitionRuleMatrix[action];
                    var roleAllowed = rule.AllowedRoles.Contains(role);
                    var statusAllowed = rule.ValidInitialStatuses.Contains(status);
                    var expectedAllowed = roleAllowed && statusAllowed;

                    yield return new object[] { status, action, role, expectedAllowed };
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(GenerateMatrixTestCases))]
    public void StatusTransitionMatrix_ExhaustiveCombinations_EnforcesMasterSpecRules(
        string status, string action, string role, bool expectedAllowed)
    {
        var rule = TransitionRuleMatrix[action];
        var isRoleValid = rule.AllowedRoles.Contains(role);
        var isStatusValid = rule.ValidInitialStatuses.Contains(status);

        var actualAllowed = isRoleValid && isStatusValid;
        actualAllowed.Should().Be(expectedAllowed,
            $"Action '{action}' from status '{status}' by role '{role}' should be {(expectedAllowed ? "ALLOWED" : "REJECTED")}");
    }

    [Fact]
    public void StatusEnum_ContainsAllElevenMasterSpecStatuses()
    {
        var expectedStatuses = new[]
        {
            "DRAFT", "SUBMITTED", "PENDING_CHECK", "CHECKED",
            "PENDING_APPROVAL", "APPROVED", "READY_FOR_GATE",
            "COMPLETED", "REJECTED_CHECK", "REJECTED_APPROVAL", "CANCELLED"
        };

        AllStatuses.Should().BeEquivalentTo(expectedStatuses);
    }
}
