import { Page, Route } from "@playwright/test";
import { mockActivePeriod } from "./course.mocks";
import { IProjectDetailsModel } from "../../src/app/viewmodels/project.model";
import { ITeamDetailsModel } from "../../src/app/viewmodels/team.model";
import {
  IProjectAssessmentModel,
  IProjectTeamAssessmentStatusModel,
  IPeerAssessmentModel,
  IAssessmentResultModel,
} from "../../src/app/viewmodels/projectassessment.model";

export const mockProjectWithAssessments: IProjectDetailsModel = {
  id: 10,
  code: "proj1",
  description: "Project 1: Web App",
  components: [],
  teams: [
    { id: 1, name: "Team 1" },
    { id: 2, name: "Team 2" },
    { id: 3, name: "Team 3" },
  ],
  assignments: [],
};

export const mockTeamsDetails: ITeamDetailsModel[] = [
  {
    id: 1,
    name: "Team 1",
    members: [
      { userId: 202, name: "Student Guts" },
      { userId: 203, name: "Alice TeamMate" },
      { userId: 204, name: "Charlie Third" },
    ],
  },
  {
    id: 2,
    name: "Team 2",
    members: [{ userId: 301, name: "Bob Incomplete" }],
  },
  {
    id: 3,
    name: "Team 3",
    members: [],
  },
];

export const mockCourseContentsWithProject = {
  id: 1,
  code: "NET-ADV",
  name: ".NET Advanced",
  chapters: [],
  projects: [
    {
      id: 10,
      code: "proj1",
      description: "Project 1: Web App",
      assignments: [],
    },
  ],
};

export const mockAssessmentList: IProjectAssessmentModel[] = [
  {
    id: 101,
    description: "Sprint 1 Peer Assessment",
    openOnUtc: new Date(Date.now() - 3600000 * 24).toISOString(), // 1 day ago (open)
    deadlineUtc: new Date(Date.now() + 3600000 * 24 * 7).toISOString(), // 7 days in future
    teamStatus: {
      id: 501,
      teamId: 1,
      isComplete: false,
      peerIds: [202, 203, 204],
      peersThatNeedToEvaluateOthers: [
        { id: 202, fullName: "Student Guts" },
        { id: 203, fullName: "Alice TeamMate" },
      ],
    },
  },
  {
    id: 102,
    description: "Sprint 2 Peer Assessment (Completed)",
    openOnUtc: new Date(Date.now() - 3600000 * 24 * 14).toISOString(),
    deadlineUtc: new Date(Date.now() - 3600000 * 24 * 2).toISOString(),
    teamStatus: {
      id: 502,
      teamId: 1,
      isComplete: true,
      peerIds: [202, 203],
      peersThatNeedToEvaluateOthers: [],
    },
  },
];

export const mockStatusAssessment101Team1: IProjectTeamAssessmentStatusModel = {
  id: 501,
  teamId: 1,
  isComplete: false,
  peerIds: [202, 203, 204],
  peersThatNeedToEvaluateOthers: [
    { id: 202, fullName: "Student Guts" },
    { id: 203, fullName: "Alice TeamMate" },
  ],
};

export const mockStatusAssessment102Team1: IProjectTeamAssessmentStatusModel = {
  id: 502,
  teamId: 1,
  isComplete: true,
  peerIds: [202, 203],
  peersThatNeedToEvaluateOthers: [],
};

export const mockStatusAssessment102Team2: IProjectTeamAssessmentStatusModel = {
  id: 504,
  teamId: 2,
  isComplete: false,
  peerIds: [301],
  peersThatNeedToEvaluateOthers: [
    { id: 301, fullName: "Bob Incomplete" },
  ],
};

export const mockStatusAssessment102Team3: IProjectTeamAssessmentStatusModel = {
  id: 505,
  teamId: 3,
  isComplete: true,
  peerIds: [],
  peersThatNeedToEvaluateOthers: [],
};

export const mockEvaluationList101: IPeerAssessmentModel[] = [
  {
    subject: { id: 202, fullName: "Student Guts" },
    user: { id: 202, fullName: "Student Guts" },
    contributionScore: 3,
    cooperationScore: 3,
    effortScore: 3,
    isSelfAssessment: true,
    explanation: "",
  },
  {
    subject: { id: 203, fullName: "Alice TeamMate" },
    user: { id: 202, fullName: "Student Guts" },
    contributionScore: -1,
    cooperationScore: -1,
    effortScore: -1,
    isSelfAssessment: false,
    explanation: "",
  },
];

export const mockMyResult102: IAssessmentResultModel = {
  assessmentDescription: "Sprint 2 Peer Assessment (Completed)",
  subject: { id: 202, fullName: "Student Guts" },
  selfAssessment: {
    subject: { id: 202, fullName: "Student Guts" },
    user: { id: 202, fullName: "Student Guts" },
    contributionScore: 4,
    cooperationScore: 3,
    effortScore: 4,
    isSelfAssessment: true,
    explanation: "High effort and technical contribution",
  },
  peerAssessments: [],
  averageResult: {
    value: 3.5,
    selfValue: 3.67,
    peerValue: 3.33,
    score: 4,
    selfScore: 4,
    peerScore: 3,
    averageValue: 3.0,
    averageSelfValue: 3.2,
    averagePeerValue: 3.0,
  },
  effortResult: {
    value: 3.5,
    selfValue: 4.0,
    peerValue: 3.0,
    score: 4,
    selfScore: 4,
    peerScore: 3,
    averageValue: 3.0,
    averageSelfValue: 3.0,
    averagePeerValue: 3.0,
  },
  cooperationResult: {
    value: 3.0,
    selfValue: 3.0,
    peerValue: 3.0,
    score: 3,
    selfScore: 3,
    peerScore: 3,
    averageValue: 3.0,
    averageSelfValue: 3.0,
    averagePeerValue: 3.0,
  },
  contributionResult: {
    value: 3.5,
    selfValue: 4.0,
    peerValue: 3.0,
    score: 4,
    selfScore: 4,
    peerScore: 3,
    averageValue: 3.0,
    averageSelfValue: 3.0,
    averagePeerValue: 3.0,
  },
  individualGrade: 0,
};

export const mockDetailedResults102: IAssessmentResultModel[] = [
  {
    assessmentDescription: "Sprint 2 Peer Assessment (Completed)",
    subject: { id: 202, fullName: "Student Guts" },
    selfAssessment: {
      subject: { id: 202, fullName: "Student Guts" },
      user: { id: 202, fullName: "Student Guts" },
      contributionScore: 4,
      cooperationScore: 3,
      effortScore: 4,
      isSelfAssessment: true,
      explanation: "Did most of the frontend architecture",
    },
    peerAssessments: [
      {
        subject: { id: 202, fullName: "Student Guts" },
        user: { id: 203, fullName: "Alice TeamMate" },
        contributionScore: 4,
        cooperationScore: 4,
        effortScore: 3,
        isSelfAssessment: false,
        explanation: "Great initiative on UI components",
      },
    ],
    averageResult: {
      value: 3.67,
      selfValue: 3.67,
      peerValue: 3.67,
      score: 4,
      selfScore: 4,
      peerScore: 4,
      averageValue: 3.0,
      averageSelfValue: 3.0,
      averagePeerValue: 3.0,
    },
    effortResult: {
      value: 3.5,
      selfValue: 4.0,
      peerValue: 3.0,
      score: 4,
      selfScore: 4,
      peerScore: 3,
      averageValue: 3.0,
      averageSelfValue: 3.0,
      averagePeerValue: 3.0,
    },
    cooperationResult: {
      value: 3.5,
      selfValue: 3.0,
      peerValue: 4.0,
      score: 4,
      selfScore: 3,
      peerScore: 4,
      averageValue: 3.0,
      averageSelfValue: 3.0,
      averagePeerValue: 3.0,
    },
    contributionResult: {
      value: 4.0,
      selfValue: 4.0,
      peerValue: 4.0,
      score: 4,
      selfScore: 4,
      peerScore: 4,
      averageValue: 3.0,
      averageSelfValue: 3.0,
      averagePeerValue: 3.0,
    },
    individualGrade: 0,
  },
  {
    subject: { id: 203, fullName: "Alice TeamMate" },
    selfAssessment: {
      subject: { id: 203, fullName: "Alice TeamMate" },
      user: { id: 203, fullName: "Alice TeamMate" },
      contributionScore: 3,
      cooperationScore: 4,
      effortScore: 3,
      isSelfAssessment: true,
      explanation: "Kept team communication active",
    },
    peerAssessments: [
      {
        subject: { id: 203, fullName: "Alice TeamMate" },
        user: { id: 202, fullName: "Student Guts" },
        contributionScore: 3,
        cooperationScore: 4,
        effortScore: 3,
        isSelfAssessment: false,
        explanation: "Very responsive and helpful",
      },
    ],
    averageResult: {
      value: 3.33,
      selfValue: 3.33,
      peerValue: 3.33,
      score: 3,
      selfScore: 3,
      peerScore: 3,
      averageValue: 3.0,
      averageSelfValue: 3.0,
      averagePeerValue: 3.0,
    },
    effortResult: {
      value: 3.0,
      selfValue: 3.0,
      peerValue: 3.0,
      score: 3,
      selfScore: 3,
      peerScore: 3,
      averageValue: 3.0,
      averageSelfValue: 3.0,
      averagePeerValue: 3.0,
    },
    cooperationResult: {
      value: 4.0,
      selfValue: 4.0,
      peerValue: 4.0,
      score: 4,
      selfScore: 4,
      peerScore: 4,
      averageValue: 3.0,
      averageSelfValue: 3.0,
      averagePeerValue: 3.0,
    },
    contributionResult: {
      value: 3.0,
      selfValue: 3.0,
      peerValue: 3.0,
      score: 3,
      selfScore: 3,
      peerScore: 3,
      averageValue: 3.0,
      averageSelfValue: 3.0,
      averagePeerValue: 3.0,
    },
    individualGrade: 0,
  },
];

export interface SetupPeerAssessmentOptions {
  assessments?: IProjectAssessmentModel[];
  emptyAssessments?: boolean;
  status101Team1?: IProjectTeamAssessmentStatusModel;
}

async function handleStatusRoute(
  route: Route,
  url: string,
  status102Team1: IProjectTeamAssessmentStatusModel,
  status101Team1: IProjectTeamAssessmentStatusModel,
): Promise<void> {
  if (url.includes("/of-team/2/")) {
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(mockStatusAssessment102Team2),
    });
    return;
  }
  if (url.includes("/of-team/3/")) {
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(mockStatusAssessment102Team3),
    });
    return;
  }
  const statusBody = url.includes("/of-project-assessment/102/")
    ? status102Team1
    : status101Team1;
  await route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify(statusBody),
  });
}

async function handleDetailedResultsRoute(route: Route, url: string): Promise<void> {
  if (url.includes("/of-team/3/")) {
    const team3Results = mockDetailedResults102.map((r) => ({
      ...r,
      subject: { ...r.subject, fullName: r.subject.fullName + " (Team 3)" },
    }));
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(team3Results),
    });
    return;
  }
  await route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify(mockDetailedResults102),
  });
}

async function handleProjectTeamsRoute(
  route: Route,
  url: string,
  method: string,
  teams: ITeamDetailsModel[],
): Promise<boolean> {
  const leaveMatch = /\/teams\/(\d+)\/leave/.exec(url);
  if (method === "POST" && leaveMatch) {
    const team = teams.find((t) => t.id === Number(leaveMatch[1]));
    if (team) {
      team.members = team.members.filter((m) => m.userId !== 202);
    }
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({}),
    });
    return true;
  }

  const joinMatch = /\/teams\/(\d+)\/join/.exec(url);
  if (method === "POST" && joinMatch) {
    const team = teams.find((t) => t.id === Number(joinMatch[1]));
    if (team && !team.members.some((m) => m.userId === 202)) {
      team.members.push({ userId: 202, name: "Student Guts" });
    }
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({}),
    });
    return true;
  }

  const removeMatch = /\/teams\/(\d+)\/remove/.exec(url);
  if (method === "POST" && removeMatch) {
    const userIdToRemove = Number(route.request().postDataJSON());
    const team = teams.find((t) => t.id === Number(removeMatch[1]));
    if (team) {
      team.members = team.members.filter((m) => m.userId !== userIdToRemove);
    }
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify({}),
    });
    return true;
  }

  if (method === "GET") {
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(teams),
    });
    return true;
  }

  return false;
}

function updateStatusPeerInclusion(
  status: IProjectTeamAssessmentStatusModel,
  peerId: number,
  isIncluded: boolean,
  teamMembers: { userId: number; name: string }[],
): IProjectTeamAssessmentStatusModel {
  const currentPeerIds = status.peerIds || [];
  const member = teamMembers.find((m) => m.userId === peerId);
  if (isIncluded && !currentPeerIds.includes(peerId)) {
    const updatedPending = [
      ...(status.peersThatNeedToEvaluateOthers || []),
      ...(member &&
      !(status.peersThatNeedToEvaluateOthers || []).some((p) => p.id === peerId)
        ? [{ id: peerId, fullName: member.name }]
        : []),
    ];
    return {
      ...status,
      isComplete: false,
      peerIds: [...currentPeerIds, peerId],
      peersThatNeedToEvaluateOthers: updatedPending,
    };
  }
  if (!isIncluded) {
    return {
      ...status,
      peerIds: currentPeerIds.filter((id) => id !== peerId),
      peersThatNeedToEvaluateOthers: (
        status.peersThatNeedToEvaluateOthers || []
      ).filter((p) => p.id !== peerId),
    };
  }
  return status;
}

async function fulfillJson(
  route: Route,
  body: unknown,
  status = 200,
): Promise<void> {
  await route.fulfill({
    status,
    contentType: "application/json",
    body: JSON.stringify(body),
  });
}

async function handleProjectAssessmentGet(
  route: Route,
  url: string,
  assessments: IProjectAssessmentModel[],
): Promise<boolean> {
  if (url.includes("/of-project/10")) {
    await fulfillJson(route, assessments);
    return true;
  }
  const singleMatch = /\/api\/project-assessments\/(\d+)$/.exec(url);
  if (!singleMatch) {
    return false;
  }
  const assessmentId = Number(singleMatch[1]);
  const found = assessments.find((a) => a.id === assessmentId);
  if (!found) {
    return false;
  }
  await fulfillJson(route, found);
  return true;
}

async function handleProjectAssessmentPost(
  route: Route,
  assessments: IProjectAssessmentModel[],
): Promise<void> {
  const data = route.request().postDataJSON();
  const newAssessment: IProjectAssessmentModel = {
    id: 103,
    description: data.description,
    openOnUtc: data.openOn || new Date().toISOString(),
    deadlineUtc:
      data.deadline || new Date(Date.now() + 86400000 * 7).toISOString(),
    teamStatus: {
      id: 503,
      teamId: 1,
      isComplete: false,
      peerIds: [202, 203, 204],
      peersThatNeedToEvaluateOthers: [
        { id: 202, fullName: "Student Guts" },
        { id: 203, fullName: "Alice TeamMate" },
      ],
    },
  };
  assessments.push(newAssessment);
  await fulfillJson(route, newAssessment, 201);
}

async function handleProjectAssessmentDelete(
  route: Route,
  url: string,
  assessments: IProjectAssessmentModel[],
): Promise<IProjectAssessmentModel[]> {
  const idMatch = /\/api\/project-assessments\/(\d+)/.exec(url);
  const updated = idMatch
    ? assessments.filter((a) => a.id !== Number(idMatch[1]))
    : assessments;
  await fulfillJson(route, {});
  return updated;
}

async function handleProjectAssessmentPut(
  route: Route,
  url: string,
  assessments: IProjectAssessmentModel[],
  syncMissingMembersForTeam1: (id: number) => void,
): Promise<void> {
  const idMatch = /\/api\/project-assessments\/(\d+)/.exec(url);
  if (idMatch) {
    const assessmentId = Number(idMatch[1]);
    const data = route.request().postDataJSON();
    const existing = assessments.find((a) => a.id === assessmentId);
    if (existing) {
      const oldDeadlineMs = existing.deadlineUtc
        ? new Date(existing.deadlineUtc).getTime()
        : 0;
      const newDeadlineMs = data.deadline
        ? new Date(data.deadline).getTime()
        : 0;
      existing.description = data.description ?? existing.description;
      existing.openOnUtc = data.openOn ?? existing.openOnUtc;
      existing.deadlineUtc = data.deadline ?? existing.deadlineUtc;
      if (newDeadlineMs > oldDeadlineMs && newDeadlineMs > Date.now()) {
        syncMissingMembersForTeam1(assessmentId);
      }
    }
  }
  await fulfillJson(route, {});
}

async function handlePeerInclusionPut(
  route: Route,
  assessmentId: number,
  peerId: number,
  teams: ITeamDetailsModel[],
  excludedPeerIdsByAssessment: Map<number, Set<number>>,
  getStatus: (id: number) => IProjectTeamAssessmentStatusModel,
  setStatus: (id: number, status: IProjectTeamAssessmentStatusModel) => void,
): Promise<void> {
  const isIncluded = Boolean(route.request().postDataJSON());
  const team1Members = teams.find((t) => t.id === 1)?.members || [];
  const excluded =
    excludedPeerIdsByAssessment.get(assessmentId) || new Set<number>();
  if (isIncluded) {
    excluded.delete(peerId);
  } else {
    excluded.add(peerId);
  }
  excludedPeerIdsByAssessment.set(assessmentId, excluded);

  const updated = updateStatusPeerInclusion(
    getStatus(assessmentId),
    peerId,
    isIncluded,
    team1Members,
  );
  setStatus(assessmentId, updated);
  await fulfillJson(route, updated);
}

/**
 * Registers network route mocks for peer assessments, projects, and related evaluation APIs.
 */
export async function setupPeerAssessmentApiMocks(
  page: Page,
  options: SetupPeerAssessmentOptions = {},
) {
  let assessments: IProjectAssessmentModel[];
  if (options.emptyAssessments) {
    assessments = [];
  } else if (options.assessments) {
    assessments = options.assessments.map((a) => ({ ...a }));
  } else {
    assessments = mockAssessmentList.map((a) => ({ ...a }));
  }

  const teams: ITeamDetailsModel[] = mockTeamsDetails.map((t) => ({
    ...t,
    members: [...t.members],
  }));

  const initial101 = options.status101Team1 || mockStatusAssessment101Team1;
  let status101Team1: IProjectTeamAssessmentStatusModel = {
    ...initial101,
    peerIds: [...(initial101.peerIds || [])],
    peersThatNeedToEvaluateOthers: [
      ...(initial101.peersThatNeedToEvaluateOthers || []),
    ],
  };

  let status102Team1: IProjectTeamAssessmentStatusModel = {
    ...mockStatusAssessment102Team1,
    peerIds: [...(mockStatusAssessment102Team1.peerIds || [])],
    peersThatNeedToEvaluateOthers: [
      ...(mockStatusAssessment102Team1.peersThatNeedToEvaluateOthers || []),
    ],
  };

  const excludedPeerIdsByAssessment = new Map<number, Set<number>>([
    [101, new Set<number>()],
    [102, new Set<number>()],
  ]);

  const syncMissingMembersForTeam1 = (assessmentId: number) => {
    const team1 = teams.find((t) => t.id === 1);
    if (!team1) return;
    const excluded = excludedPeerIdsByAssessment.get(assessmentId) || new Set();
    let targetStatus = assessmentId === 102 ? status102Team1 : status101Team1;
    for (const member of team1.members) {
      if (
        !targetStatus.peerIds?.includes(member.userId) &&
        !excluded.has(member.userId)
      ) {
        targetStatus = updateStatusPeerInclusion(
          targetStatus,
          member.userId,
          true,
          team1.members,
        );
      }
    }
    if (assessmentId === 102) {
      status102Team1 = targetStatus;
    } else {
      status101Team1 = targetStatus;
    }
  };

  // 1. Periods endpoint
  await page.route("**/api/periods", async (route) => {
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(mockActivePeriod),
    });
  });

  // 2. Course details & project teams endpoints
  await page.route("**/api/courses/1**", async (route) => {
    const url = route.request().url();
    const method = route.request().method();

    if (
      url.includes("/projects/proj1/teams") &&
      (await handleProjectTeamsRoute(route, url, method, teams))
    ) {
      return;
    }

    if (url.includes("/projects/proj1")) {
      await route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify(mockProjectWithAssessments),
      });
      return;
    }

    if (url.includes("/gamification/config")) {
      await route.fulfill({
        status: 200,
        contentType: "application/json",
        body: JSON.stringify({ isGamificationEnabled: false }),
      });
      return;
    }

    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(mockCourseContentsWithProject),
    });
  });

  // 3. Project assessments CRUD
  await page.route("**/api/project-assessments**", async (route) => {
    const method = route.request().method();
    const url = route.request().url();

    if (
      method === "GET" &&
      (await handleProjectAssessmentGet(route, url, assessments))
    ) {
      return;
    }
    if (method === "POST") {
      await handleProjectAssessmentPost(route, assessments);
      return;
    }
    if (method === "DELETE") {
      assessments = await handleProjectAssessmentDelete(route, url, assessments);
      return;
    }
    if (method === "PUT") {
      await handleProjectAssessmentPut(
        route,
        url,
        assessments,
        syncMissingMembersForTeam1,
      );
      return;
    }

    await route.fallback();
  });

  // 4. Project team assessment status, results, and evaluations
  await page.route("**/api/project-team-assessments/**", async (route) => {
    const url = route.request().url();
    const method = route.request().method();

    if (url.includes("/status")) {
      if (
        url.includes("/of-project-assessment/101/") &&
        url.includes("/of-team/1/")
      ) {
        await fulfillJson(route, status101Team1);
        return;
      }
      await handleStatusRoute(route, url, status102Team1, status101Team1);
      return;
    }

    const inclusionMatch =
      /\/of-project-assessment\/(\d+)\/of-team\/(\d+)\/peers\/(\d+)\/inclusion/.exec(
        url,
      );
    if (method === "PUT" && inclusionMatch) {
      await handlePeerInclusionPut(
        route,
        Number(inclusionMatch[1]),
        Number(inclusionMatch[3]),
        teams,
        excludedPeerIdsByAssessment,
        (id) => (id === 102 ? status102Team1 : status101Team1),
        (id, updated) => {
          if (id === 102) {
            status102Team1 = updated;
          } else {
            status101Team1 = updated;
          }
        },
      );
      return;
    }

    if (url.includes("/peer-assessments")) {
      await fulfillJson(route, method === "GET" ? mockEvaluationList101 : {});
      return;
    }

    if (url.includes("/my-result")) {
      await fulfillJson(route, mockMyResult102);
      return;
    }

    if (url.includes("/detailed-results")) {
      await handleDetailedResultsRoute(route, url);
      return;
    }

    await route.fallback();
  });
}
