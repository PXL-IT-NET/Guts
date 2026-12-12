import { test, expect } from "../fixtures/auth.fixture";
import {
  mockAssessmentList,
  setupPeerAssessmentApiMocks,
} from "../mocks/peer-assessment.mocks";
import {
  ProjectAssessmentOverviewPage,
  PeerEvaluationFormPage,
  StudentMyResultPage,
  LectorDetailedResultsPage,
  ProjectTeamsPage,
} from "../pages/peer-assessment.po";

test.describe("Project Team Peer Assessments (Feature 001)", () => {
  test("student views project assessments list with completion and missing peer status (US-3, AC-3)", async ({
    studentPage,
  }) => {
    await setupPeerAssessmentApiMocks(studentPage);

    const overviewPage = new ProjectAssessmentOverviewPage(studentPage);
    await overviewPage.goto(1, "proj1");

    // Title and table presence
    await expect(overviewPage.pageTitle).toBeVisible();
    await expect(overviewPage.peerAssessmentsTab).toBeVisible();
    await expect(overviewPage.peerAssessmentsTab).toHaveClass(/active/);
    await expect(overviewPage.assessmentTable).toBeVisible();
    await expect(overviewPage.assessmentRows).toHaveCount(2);

    // Row 1: Sprint 1 (Open, Incomplete)
    const row1 = overviewPage.getRowByDescription("Sprint 1 Peer Assessment");
    await expect(row1).toContainText("Not completed");
    await expect(row1).toContainText("Peers that need to evaluate others:");
    await expect(row1).toContainText("Student Guts");
    await expect(row1).toContainText("Alice TeamMate");

    // Student is a member of Team 1, so they see "Evaluate self and others"
    const evaluateBtn = row1.getByRole("link", {
      name: "Evaluate self and others",
    });
    await expect(evaluateBtn).toBeVisible();

    // Row 2: Sprint 2 (Completed)
    const row2 = overviewPage.getRowByDescription(
      "Sprint 2 Peer Assessment (Completed)",
    );
    await expect(row2).toContainText("Completed");

    // Student sees "View my result" for completed assessment
    const viewMyResultBtn = row2.getByRole("link", {
      name: "View my result",
    });
    await expect(viewMyResultBtn).toBeVisible();

    // Student must NOT see lector controls
    await expect(overviewPage.addPeerAssessmentButton).toHaveCount(0);
    await expect(overviewPage.viewResultsButton).toHaveCount(0);
    await expect(row1.getByRole("button", { name: "Edit" })).toHaveCount(0);
    await expect(row1.getByRole("button", { name: "Delete" })).toHaveCount(0);
  });

  test("student fills peer evaluation and verifies non-average score explanation requirement (US-2, AC-4, DR-6)", async ({
    studentPage,
  }) => {
    await setupPeerAssessmentApiMocks(studentPage);

    const formPage = new PeerEvaluationFormPage(studentPage);
    await formPage.goto(1, "proj1", 101, 1);

    await expect(formPage.pageTitle).toBeVisible();
    await expect(formPage.table).toBeVisible();
    await expect(formPage.rows).toHaveCount(2);

    // Row for Alice TeamMate
    const aliceRow = formPage.getRowForSubject("Alice TeamMate");
    await expect(aliceRow).toBeVisible();

    const aliceDropdowns = formPage.getScoreDropdowns(aliceRow);
    const aliceExplanation = formPage.getExplanationTextarea(aliceRow);

    // Select "Above group average (4)" for contribution
    await aliceDropdowns.contribution.selectOption("4");
    await aliceDropdowns.effort.selectOption("3");
    await aliceDropdowns.cooperation.selectOption("3");

    // AC-4 / DR-6: Because score is 4 (not Average 3) and explanation is empty, it must be marked invalid
    await expect(aliceExplanation).toHaveClass(/is-invalid/);

    // Entering an explanation should resolve the invalid state
    await aliceExplanation.fill(
      "Alice took proactive leadership on backend API integrations.",
    );
    await expect(aliceExplanation).not.toHaveClass(/is-invalid/);

    // Save evaluations
    await formPage.saveButton.click();

    // After successful submission, user is navigated back to the assessment overview
    await studentPage.waitForURL("**/courses/1/projects/proj1/assessments");
    const overviewPage = new ProjectAssessmentOverviewPage(studentPage);
    await expect(overviewPage.pageTitle).toBeVisible();
  });

  test("student views own summary result with peer vs self comparison and privacy safeguards (US-4, AC-6)", async ({
    studentPage,
  }) => {
    await setupPeerAssessmentApiMocks(studentPage);

    const myResultPage = new StudentMyResultPage(studentPage);
    await myResultPage.goto(1, "proj1", 102, 1);

    await expect(myResultPage.pageTitle).toBeVisible();
    await expect(myResultPage.pageTitle).toContainText(
      "Sprint 2 Peer Assessment (Completed) - Your results",
    );

    // Self and peer score dropdown values in General card
    await expect(myResultPage.selfScoreSelect).toBeVisible();
    await expect(myResultPage.selfScoreSelect).toHaveValue("4");

    await expect(myResultPage.peerScoreSelect).toBeVisible();
    await expect(myResultPage.peerScoreSelect).toHaveValue("3");

    // Radar chart canvas is rendered
    await expect(myResultPage.radarChart).toBeVisible();

    // AC-6 / Authorization: Student should not see raw peer breakdown tables
    await expect(studentPage.locator("table")).toHaveCount(0);
  });

  test("lector views detailed results, navigates completed teams skipping incomplete teams, and inspects feedback (US-5, AC-7)", async ({
    teacherPage,
  }) => {
    await setupPeerAssessmentApiMocks(teacherPage);

    const resultsPage = new LectorDetailedResultsPage(teacherPage);
    await resultsPage.goto(1, "proj1", 102, 1);

    await expect(resultsPage.pageTitle).toBeVisible();
    await expect(resultsPage.pageTitle).toContainText(
      "Sprint 2 Peer Assessment (Completed) - Results",
    );

    // 1. Verify tab: "Peer assessments" is present (not active), new tab "Assessment results 'Team 1'" is active
    await expect(resultsPage.peerAssessmentsTab).toBeVisible();
    await expect(resultsPage.peerAssessmentsTab).not.toHaveClass(/active/);
    await expect(resultsPage.assessmentResultsTab).toBeVisible();
    await expect(resultsPage.assessmentResultsTab).toHaveClass(/active/);
    await expect(resultsPage.assessmentResultsTab).toContainText(
      "Assessment results 'Team 1'",
    );

    // 2. Verify team name is displayed between Previous and Next links
    await expect(resultsPage.teamTitle).toContainText("Team 1");
    await expect(resultsPage.previousLink).toBeVisible();
    await expect(resultsPage.previousLink).toHaveClass(/disabled/);
    await expect(resultsPage.nextLink).toBeVisible();
    await expect(resultsPage.nextLink).not.toHaveClass(/disabled/);

    // 3. Verify team grade input and calculation
    await expect(resultsPage.teamGradeInput).toBeVisible();
    await resultsPage.teamGradeInput.fill("15");
    await expect(resultsPage.individualScoreInputs.first()).toBeVisible();

    // 4. Inspect detailed accordion item
    const studentAccordionBtn = resultsPage.accordionButtons.filter({
      hasText: "About Student Guts",
    });
    await expect(studentAccordionBtn).toBeVisible();
    await studentAccordionBtn.click();

    const feedbackTable = resultsPage.page.locator(
      'table[aria-label="Assessements about Student Guts"]',
    );
    await expect(feedbackTable).toBeVisible();
    await expect(feedbackTable).toContainText("Alice TeamMate");
    const peerExplanation = feedbackTable.locator(
      "textarea#peerAssessmentExplanation",
    );
    await expect(peerExplanation).toHaveValue(
      "Great initiative on UI components",
    );

    // 5. Navigate to Next completed team:
    // Team 2 is incomplete (mockStatusAssessment102Team2.isComplete === false),
    // so Next link must skip Team 2 and point directly to Team 3!
    await resultsPage.nextLink.click();
    await teacherPage.waitForURL(
      "**/courses/1/projects/proj1/assessments/102/teams/3/detailed-results",
    );

    // Verify Team 3 is displayed in header tab and between Previous/Next
    await expect(resultsPage.teamTitle).toContainText("Team 3");
    await expect(resultsPage.assessmentResultsTab).toContainText(
      "Assessment results 'Team 3'",
    );
    await expect(resultsPage.nextLink).toHaveClass(/disabled/);
    await expect(resultsPage.previousLink).not.toHaveClass(/disabled/);

    // 6. Navigate Previous from Team 3 -> skips incomplete Team 2 and returns to Team 1
    await resultsPage.previousLink.click();
    await teacherPage.waitForURL(
      "**/courses/1/projects/proj1/assessments/102/teams/1/detailed-results",
    );
    await expect(resultsPage.teamTitle).toContainText("Team 1");
    await expect(resultsPage.assessmentResultsTab).toContainText(
      "Assessment results 'Team 1'",
    );

    // 7. Clicking "Peer assessments" tab navigates back to overview
    await resultsPage.peerAssessmentsTab.click();
    await teacherPage.waitForURL("**/courses/1/projects/proj1/assessments");
    const overviewPage = new ProjectAssessmentOverviewPage(teacherPage);
    await expect(overviewPage.pageTitle).toBeVisible();
    await expect(overviewPage.peerAssessmentsTab).toHaveClass(/active/);
  });

  test("lector creates and deletes project assessment (US-1, AC-1)", async ({
    teacherPage,
  }) => {
    await setupPeerAssessmentApiMocks(teacherPage);

    const overviewPage = new ProjectAssessmentOverviewPage(teacherPage);
    await overviewPage.goto(1, "proj1");

    // Lector sees "Add peer assessment"
    await expect(overviewPage.addPeerAssessmentButton).toBeVisible();

    // Completed assessment has "View results" link for lector
    const row2 = overviewPage.getRowByDescription(
      "Sprint 2 Peer Assessment (Completed)",
    );
    await expect(
      row2.getByRole("link", { name: "View results" }),
    ).toBeVisible();

    // 1. Create a new peer assessment
    await overviewPage.addPeerAssessmentButton.click();
    await expect(overviewPage.modalTitle).toContainText("Add peer assessment");

    await overviewPage.fillAddModal(
      "Sprint 3 Final Evaluation",
      "2026-12-01T08:00",
      "2026-12-15T23:59",
    );
    await overviewPage.modalSaveButton.click();

    // Modal closes and new assessment appears in the list
    const row3 = overviewPage.getRowByDescription("Sprint 3 Final Evaluation");
    await expect(row3).toBeVisible();

    // 2. Delete an assessment
    // Handle the browser confirm dialog
    teacherPage.once("dialog", async (dialog) => {
      expect(dialog.message()).toContain("Sprint 1 Peer Assessment");
      await dialog.accept();
    });

    const row1 = overviewPage.getRowByDescription("Sprint 1 Peer Assessment");
    const deleteBtn = row1.getByRole("button", { name: "Delete" });
    await deleteBtn.click();

    // Verify row 1 is removed
    await expect(
      overviewPage.getRowByDescription("Sprint 1 Peer Assessment"),
    ).toHaveCount(0);
  });

  test("displays empty state when project has no assessments configured", async ({
    studentPage,
  }) => {
    await setupPeerAssessmentApiMocks(studentPage, { emptyAssessments: true });

    const overviewPage = new ProjectAssessmentOverviewPage(studentPage);
    await overviewPage.goto(1, "proj1");

    await expect(overviewPage.emptyMessage).toBeVisible();
    await expect(overviewPage.assessmentTable).toHaveCount(0);
  });

  test("student leaves a team with incomplete peer assessment warning and joins another team (AC-8, AC-9, DR-11)", async ({
    studentPage,
  }) => {
    await setupPeerAssessmentApiMocks(studentPage);

    const teamsPage = new ProjectTeamsPage(studentPage);
    await teamsPage.goto(1, "proj1");

    await expect(teamsPage.pageTitle).toBeVisible();
    const leaveBtn = teamsPage.getLeaveTeamButton("Team 1");
    await expect(leaveBtn).toBeVisible();

    studentPage.once("dialog", async (dialog) => {
      expect(dialog.message()).toContain(
        "incomplete peer assessments for this project will be deleted",
      );
      await dialog.accept();
    });

    await leaveBtn.click();

    await expect(studentPage.getByText("Please join a team...")).toBeVisible();
    await teamsPage.getTeamAccordionButton("Team 2").click();
    const joinTeam2Btn = teamsPage.getJoinTeamButton("Team 2");
    await expect(joinTeam2Btn).toBeVisible();
    await joinTeam2Btn.click();

    await expect(teamsPage.getLeaveTeamButton("Team 2")).toBeVisible();
  });

  test("lector edits team, toggles peer inclusion for incomplete assessment, and removes member from team (AC-5, AC-8, AC-9, DR-4)", async ({
    teacherPage,
  }) => {
    await setupPeerAssessmentApiMocks(teacherPage);

    const teamsPage = new ProjectTeamsPage(teacherPage);
    await teamsPage.goto(1, "proj1");

    await expect(teamsPage.pageTitle).toBeVisible();
    await teamsPage.getTeamAccordionButton("Team 1").click();

    const editTeamBtn = teacherPage
      .getByRole("button", { name: "Edit team" })
      .first();
    await expect(editTeamBtn).toBeVisible();
    await editTeamBtn.click();

    await expect(teamsPage.modalTitle).toContainText("Edit team");
    await expect(teamsPage.modalSaveButton).toBeDisabled();

    // Incomplete assessment (101) shows peer inclusion checkboxes for all members.
    // Completed assessment (102) hides checkboxes for already-included peers (202),
    // while showing an unchecked reopen checkbox for missing member Charlie Third (204).
    const charlieCheckbox101 = teamsPage.getPeerInclusionCheckbox(101, 204);
    await expect(charlieCheckbox101).toBeVisible();
    await expect(charlieCheckbox101).toBeChecked();
    await expect(teamsPage.getPeerInclusionCheckbox(102, 202)).toHaveCount(0);
    const charlieCheckbox102 = teamsPage.getPeerInclusionCheckbox(102, 204);
    await expect(charlieCheckbox102).toBeVisible();
    await expect(charlieCheckbox102).not.toBeChecked();

    // Exclude Charlie Third (204) from Sprint 1 Peer Assessment (101) -> Save changes button becomes enabled
    await charlieCheckbox101.uncheck();
    await expect(charlieCheckbox101).not.toBeChecked();
    await expect(teamsPage.modalSaveButton).toBeEnabled();

    // Re-include Charlie Third (204) -> Save changes button becomes disabled again since it matches initial state
    await charlieCheckbox101.check();
    await expect(charlieCheckbox101).toBeChecked();
    await expect(teamsPage.modalSaveButton).toBeDisabled();

    // Uncheck again and click Save changes -> confirms peer inclusion change, persists it, and closes modal
    await charlieCheckbox101.uncheck();
    await expect(teamsPage.modalSaveButton).toBeEnabled();

    teacherPage.once("dialog", async (dialog) => {
      expect(dialog.message()).toContain(
        "- 'Sprint 1 Peer Assessment': exclude Charlie Third",
      );
      expect(dialog.message()).toContain(
        "Excluding a peer will permanently delete all peer evaluations already saved by or for that peer",
      );
      await dialog.accept();
    });

    await teamsPage.modalSaveButton.click();
    await expect(teamsPage.modalContainer).toHaveCount(0);

    // Reopen Edit team modal to verify exclusion persisted and remove Charlie Third from the team
    await editTeamBtn.click();
    await expect(teamsPage.modalTitle).toContainText("Edit team");
    await expect(teamsPage.getPeerInclusionCheckbox(101, 204)).not.toBeChecked();

    // Remove Charlie Third from the team
    const charlieRow = teamsPage.getMemberRowInModal("Charlie Third");
    await expect(charlieRow).toBeVisible();

    teacherPage.once("dialog", async (dialog) => {
      expect(dialog.message()).toContain(
        "incomplete peer assessments of this member will also be deleted",
      );
      await dialog.accept();
    });

    await charlieRow.getByRole("button", { name: "Remove" }).click();

    await expect(teamsPage.getMemberRowInModal("Charlie Third")).toHaveCount(0);
  });

  test("excluded team member does not see 'Evaluate self and others' or 'View my result' buttons on assessment overview (AC-6, AC-9, DR-4)", async ({
    studentPage,
  }) => {
    await setupPeerAssessmentApiMocks(studentPage);

    // Override status routes so student 202 (who is a member of Team 1) is NOT in peerIds
    await studentPage.route(
      "**/api/project-team-assessments/**/status",
      async (route) => {
        const url = route.request().url();
        if (url.includes("/of-project-assessment/101/")) {
          await route.fulfill({
            status: 200,
            contentType: "application/json",
            body: JSON.stringify({
              id: 501,
              teamId: 1,
              isComplete: false,
              peerIds: [203, 204], // student 202 is excluded
              peersThatNeedToEvaluateOthers: [
                { id: 203, fullName: "Alice TeamMate" },
              ],
            }),
          });
          return;
        }
        await route.fulfill({
          status: 200,
          contentType: "application/json",
          body: JSON.stringify({
            id: 502,
            teamId: 1,
            isComplete: true,
            peerIds: [203, 204], // student 202 is excluded
            peersThatNeedToEvaluateOthers: [],
          }),
        });
      },
    );

    const overviewPage = new ProjectAssessmentOverviewPage(studentPage);
    await overviewPage.goto(1, "proj1");

    const row1 = overviewPage.getRowByDescription("Sprint 1 Peer Assessment");
    await expect(row1).toContainText("Not completed");
    await expect(
      row1.getByRole("link", { name: "Evaluate self and others" }),
    ).toHaveCount(0);

    const row2 = overviewPage.getRowByDescription(
      "Sprint 2 Peer Assessment (Completed)",
    );
    await expect(row2).toContainText("Completed");
    await expect(
      row2.getByRole("link", { name: "View my result" }),
    ).toHaveCount(0);
  });

  test("lector sees missing member on completed assessment, reopens it via Edit Team, and preserves existing peers (US-6, AC-5, AC-9)", async ({
    teacherPage,
  }) => {
    await setupPeerAssessmentApiMocks(teacherPage);

    const overviewPage = new ProjectAssessmentOverviewPage(teacherPage);
    await overviewPage.goto(1, "proj1");

    const row2 = overviewPage.getRowByDescription(
      "Sprint 2 Peer Assessment (Completed)",
    );
    await expect(row2).toContainText("Completed");
    await expect(overviewPage.getMissingPeersNotice(row2)).toContainText(
      "Not included: Charlie Third",
    );

    const teamsPage = new ProjectTeamsPage(teacherPage);
    await teamsPage.goto(1, "proj1");
    await teamsPage.getTeamAccordionButton("Team 1").click();
    await teacherPage.getByRole("button", { name: "Edit team" }).first().click();

    await expect(teamsPage.modalTitle).toContainText("Edit team");
    // Already-included peers on completed assessment 102 remain locked (no checkbox)
    await expect(teamsPage.getPeerInclusionCheckbox(102, 202)).toHaveCount(0);
    await expect(teamsPage.getPeerInclusionCheckbox(102, 203)).toHaveCount(0);

    // Late joiner Charlie Third (204) shows the reopen checkbox
    const charlieRow = teamsPage.getMemberRowInModal("Charlie Third");
    await expect(charlieRow).toContainText("(reopens completed assessment)");
    const charlieCheckbox102 = teamsPage.getPeerInclusionCheckbox(102, 204);
    await expect(charlieCheckbox102).not.toBeChecked();

    await charlieCheckbox102.check();
    await expect(teamsPage.modalSaveButton).toBeEnabled();

    teacherPage.once("dialog", async (dialog) => {
      expect(dialog.message()).toContain(
        "- 'Sprint 2 Peer Assessment (Completed)': include Charlie Third (reopens completed assessment)",
      );
      expect(dialog.message()).toContain(
        "Reopening a completed assessment preserves all existing peer evaluations",
      );
      await dialog.accept();
    });

    await teamsPage.modalSaveButton.click();
    await expect(teamsPage.modalContainer).toHaveCount(0);

    // Return to overview -> Sprint 2 is now reopened (no longer Completed) with Charlie Third listed as needing to evaluate
    await overviewPage.goto(1, "proj1");
    const updatedRow2 = overviewPage.getRowByDescription(
      "Sprint 2 Peer Assessment (Completed)",
    );
    await expect(
      updatedRow2.locator("span.text-success", { hasText: "Completed" }),
    ).toHaveCount(0);
    await expect(updatedRow2).toContainText("Not open");
    await expect(updatedRow2).toContainText(
      "Charlie Third (Missed the closing deadline)",
    );
    await expect(overviewPage.getMissingPeersNotice(updatedRow2)).toHaveCount(0);
  });

  test("lector extends Closed on deadline into future: syncs missing members, reopens completed assessment, and respects manual exclusions (US-6, AC-1, AC-9)", async ({
    teacherPage,
  }) => {
    await setupPeerAssessmentApiMocks(teacherPage);

    // 1. Exclude Charlie Third (204) from Sprint 1 via Edit Team
    const teamsPage = new ProjectTeamsPage(teacherPage);
    await teamsPage.goto(1, "proj1");
    await teamsPage.getTeamAccordionButton("Team 1").click();
    await teacherPage.getByRole("button", { name: "Edit team" }).first().click();

    await teamsPage.getPeerInclusionCheckbox(101, 204).uncheck();
    teacherPage.once("dialog", async (dialog) => {
      await dialog.accept();
    });
    await teamsPage.modalSaveButton.click();
    await expect(teamsPage.modalContainer).toHaveCount(0);

    // 2. Navigate to Peer Assessments overview -> both Sprint 1 (excluded) and Sprint 2 (late joiner) show Charlie Third not included
    const overviewPage = new ProjectAssessmentOverviewPage(teacherPage);
    await overviewPage.goto(1, "proj1");

    const row1 = overviewPage.getRowByDescription("Sprint 1 Peer Assessment");
    const row2 = overviewPage.getRowByDescription(
      "Sprint 2 Peer Assessment (Completed)",
    );
    await expect(overviewPage.getMissingPeersNotice(row1)).toContainText(
      "Not included: Charlie Third",
    );
    await expect(overviewPage.getMissingPeersNotice(row2)).toContainText(
      "Not included: Charlie Third",
    );

    // 3. Extend Sprint 2 (expired & completed) deadline into the future
    await row2.getByRole("button", { name: "Edit" }).click();
    await expect(overviewPage.modalTitle).toContainText("Edit project assessment");

    const futureDate = new Date(Date.now() + 86400000 * 14);
    const futureLocal = futureDate.toISOString().slice(0, 16);
    await overviewPage.fillEditModalDeadline(futureLocal);

    // First dismiss confirmation -> modal stays open and Sprint 2 stays Completed
    teacherPage.once("dialog", async (dialog) => {
      expect(dialog.message()).toContain(
        "Extending the 'Closed on' deadline into the future",
      );
      await dialog.dismiss();
    });
    await overviewPage.modalSaveChangesButton.click();
    await expect(overviewPage.modalTitle).toContainText("Edit project assessment");

    // Accept confirmation -> Sprint 2 reopens and includes non-excluded missing member Charlie Third
    teacherPage.once("dialog", async (dialog) => {
      await dialog.accept();
    });
    await overviewPage.modalSaveChangesButton.click();
    await expect(overviewPage.modalTitle).toHaveCount(0);

    await expect(row2).toContainText("Not completed");
    await expect(row2).toContainText("Charlie Third");
    await expect(overviewPage.getMissingPeersNotice(row2)).toHaveCount(0);

    // 4. Extend Sprint 1 deadline into the future -> manually excluded Charlie Third must NOT be re-added
    await row1.getByRole("button", { name: "Edit" }).click();
    await overviewPage.fillEditModalDeadline(futureLocal);
    teacherPage.once("dialog", async (dialog) => {
      await dialog.accept();
    });
    await overviewPage.modalSaveChangesButton.click();
    await expect(overviewPage.modalTitle).toHaveCount(0);

    await expect(overviewPage.getMissingPeersNotice(row1)).toContainText(
      "Not included: Charlie Third",
    );
  });

  test("student who joined after expired deadline cannot evaluate until teacher extends Closed on deadline (US-6, AC-1, AC-9)", async ({
    studentPage,
  }) => {
    const expiredAssessments = mockAssessmentList.map((a) =>
      a.id === 101
        ? {
            ...a,
            deadlineUtc: new Date(Date.now() - 3600000 * 24).toISOString(), // expired 1 day ago
          }
        : { ...a },
    );

    await setupPeerAssessmentApiMocks(studentPage, {
      assessments: expiredAssessments,
      status101Team1: {
        id: 501,
        teamId: 1,
        isComplete: false,
        peerIds: [203, 204], // Student 202 joined after expired deadline
        peersThatNeedToEvaluateOthers: [
          { id: 203, fullName: "Alice TeamMate" },
        ],
      },
    });

    const overviewPage = new ProjectAssessmentOverviewPage(studentPage);
    await overviewPage.goto(1, "proj1");

    const row1 = overviewPage.getRowByDescription("Sprint 1 Peer Assessment");
    await expect(row1).toContainText("Not open");
    await expect(row1).toContainText("(Missed the closing deadline)");
    await expect(
      row1.getByRole("link", { name: "Evaluate self and others" }),
    ).toHaveCount(0);

    // Simulate teacher extending Closed on deadline via API -> mock syncs Student 202 into peerIds
    const newDeadline = new Date(Date.now() + 86400000 * 10).toISOString();
    await studentPage.evaluate(async (deadline) => {
      await fetch("/api/project-assessments/101", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          id: 101,
          description: "Sprint 1 Peer Assessment",
          openOn: new Date(Date.now() - 86400000 * 2).toISOString(),
          deadline,
        }),
      });
    }, newDeadline);

    await overviewPage.goto(1, "proj1");
    const updatedRow1 = overviewPage.getRowByDescription(
      "Sprint 1 Peer Assessment",
    );
    const evaluateLink = updatedRow1.getByRole("link", {
      name: "Evaluate self and others",
    });
    await expect(evaluateLink).toBeVisible();

    await evaluateLink.click();
    await studentPage.waitForURL(
      "**/courses/1/projects/proj1/assessments/101/teams/1/evaluate",
    );
    const formPage = new PeerEvaluationFormPage(studentPage);
    await expect(formPage.getRowForSubject("Alice TeamMate")).toBeVisible();
  });
});
