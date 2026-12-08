export interface IBadgeModel {
  value: number;
  name: string;
  description: string;
  icon: string;
  xpReward: number;
}

export interface IStudentBadgeModel extends IBadgeModel {
  earnedAt: string;
}

export type IBadgeMetadataModel = IBadgeModel;

export interface IRecentXpEventModel {
  description: string;
  xpEarned: number;
  createdAt: string;
}

export interface IRecentXpGainModel {
  totalXpGained: number;
  previousVisitDate?: string | null;
  events: IRecentXpEventModel[];
}

export interface IRetroactiveXpAdjustmentModel {
  xpReclaimed: number;
  adjustedAt: string;
}

export interface IStudentGamificationProfileModel {
  userId: number;
  firstName?: string;
  lastName?: string;
  courseId: number;
  periodId: number;
  showInLeaderBoard: boolean;
  usePseudonym: boolean;
  pseudonym: string;
  avatar: string;
  classGroupId?: number | null;
  classGroupName?: string | null;
  totalXp: number;
  level: number;
  levelTitle: string;
  currentWeeklyStreak: number;
  bestWeeklyStreak: number;
  isActiveThisWeek: boolean;
  totalGreenTests: number;
  lastLeaderboardVisitDate?: string | null;
  recentGains?: IRecentXpGainModel | null;
  retroactiveXpAdjustment?: IRetroactiveXpAdjustmentModel | null;
  earnedBadges: IStudentBadgeModel[];
}

export interface ILeaderboardEntryModel {
  rank: number;
  userId: number;
  displayName: string;
  avatar: string;
  classGroupName: string;
  score: number;
  level: number;
  weeklyStreak: number;
  greenTestsCount: number;
  isCurrentUser: boolean;
  tier?: number;
  tierName?: string;
  tierIcon?: string;
  nonAuthenticCompletionsCount?: number | null;
}

export interface IHallOfFameTierModel {
  tier: number;
  tierId?: number;
  name: string;
  icon: string;
  minRank: number;
  maxRank?: number | null;
  isCurrentTier: boolean;
  studentCount: number;
}

export interface IHallOfFameTargetStudentModel {
  userId: number;
  displayName: string;
  avatar: string;
  rank: number;
  score: number;
  xpNeededToOvertake: number;
  tierName: string;
  tierIcon: string;
}

export interface IHallOfFameStudentOptionModel {
  userId: number;
  displayName: string;
  rank: number;
  score: number;
  tierName: string;
  tierIcon: string;
}

export interface IHallOfFameLeaderboardModel {
  currentTier?: IHallOfFameTierModel | null;
  visibleTiers: IHallOfFameTierModel[];
  allTiers: IHallOfFameTierModel[];
  nextTargetStudent?: IHallOfFameTargetStudentModel | null;
  currentUserRank?: number | null;
  entries: ILeaderboardEntryModel[];
  studentOptions: IHallOfFameStudentOptionModel[];
}

export interface IClassGroupLeaderboardEntryModel {
  rank: number;
  classGroupId: number;
  classGroupName: string;
  studentCount: number;
  totalGreenTests: number;
  classScore: number;
  totalXp: number;
  isCurrentUserClass?: boolean;
  currentUserContribution?: number | null;
}

export interface ICourseGamificationConfigModel {
  courseId: number;
  isGamificationEnabled: boolean;
  isWeeklyStreakEnabled: boolean;
  isLeaderboardEnabled: boolean;
  isClassCompetitionEnabled: boolean;
  isTeamSynergyEnabled: boolean;
  isBadgesEnabled: boolean;
  requireAuthenticCompletion?: boolean;
}

export interface IRetroactiveAuthenticityStudentImpactModel {
  userId: number;
  displayName: string;
  affectedAssignmentsCount: number;
  affectedChaptersCount: number;
  xpToReclaim: number;
}

export interface IRetroactiveAuthenticityReclaimPreviewModel {
  affectedStudentsCount: number;
  affectedAssignmentsCount: number;
  affectedChaptersCount: number;
  totalXpToReclaim: number;
  applied: boolean;
  studentImpacts: IRetroactiveAuthenticityStudentImpactModel[];
}

export interface ICourseClassGroupModel {
  id: number;
  name: string;
  courseId: number;
  periodId: number;
}

export interface IEnrollStudentModel {
  showInLeaderBoard: boolean;
  usePseudonym: boolean;
  pseudonym: string;
  avatar: string;
  classGroupId?: number | null;
}

export interface IAvatarModel {
  id: string;
  label: string;
  icon: string;
}

export const AVAILABLE_AVATARS: IAvatarModel[] = [
  { id: "CodeCat", label: "Code Cat", icon: "🐱" },
  { id: "DebugOwl", label: "Debug Owl", icon: "🦉" },
  { id: "BitBot", label: "Bit Bot", icon: "🤖" },
  { id: "SyntaxFox", label: "Syntax Fox", icon: "🦊" },
  { id: "LaunchRocket", label: "Launch Rocket", icon: "🚀" },
  { id: "Wizard", label: "Code Wizard", icon: "🧙" },
  { id: "JavaBeast", label: "Coffee Beast", icon: "☕" },
  { id: "SharpCoder", label: "Sharp Coder", icon: "⚡" },
  { id: "CyberNinja", label: "Cyber Ninja", icon: "🥷" },
  { id: "BugHunter", label: "Bug Hunter", icon: "🐞" },
  { id: "DevDragon", label: "Dev Dragon", icon: "🐉" },
  { id: "PixelPanda", label: "Pixel Panda", icon: "🐼" },
  { id: "CodeMonkey", label: "Code Monkey", icon: "🐵" },
  { id: "TerminalAlien", label: "Terminal Alien", icon: "👽" },
  { id: "StackUnicorn", label: "Stack Unicorn", icon: "🦄" },
  { id: "BinaryGhost", label: "Binary Ghost", icon: "👻" },
  { id: "GitOctopus", label: "Git Octopus", icon: "🐙" },
  { id: "TurboCheetah", label: "Turbo Cheetah", icon: "🐆" },
  { id: "LogicLion", label: "Logic Lion", icon: "🦁" },
  { id: "KeyboardKoala", label: "Keyboard Koala", icon: "🐨" },
  { id: "LinuxPenguin", label: "Linux Penguin", icon: "🐧" },
  { id: "RustCrab", label: "Rust Crab", icon: "🦀" },
  { id: "PythonViper", label: "Python Viper", icon: "🐍" },
  { id: "DockerWhale", label: "Docker Whale", icon: "🐳" },
  { id: "RubberDuck", label: "Rubber Duck", icon: "🦆" },
  { id: "PacketShark", label: "Packet Shark", icon: "🦈" },
  { id: "CyberWolf", label: "Cyber Wolf", icon: "🐺" },
  { id: "KernelBear", label: "Kernel Bear", icon: "🐻" },
  { id: "AgileEagle", label: "Agile Eagle", icon: "🦅" },
  { id: "RegexRaccoon", label: "Regex Raccoon", icon: "🦝" },
  { id: "CodeChameleon", label: "Code Chameleon", icon: "🦎" },
  { id: "MemoryElephant", label: "Memory Elephant", icon: "🐘" },
  { id: "DataDolphin", label: "Data Dolphin", icon: "🐬" },
  { id: "ThreadSpider", label: "Thread Spider", icon: "🕷️" },
  { id: "CacheSquirrel", label: "Cache Squirrel", icon: "🐿️" },
  { id: "TestTurtle", label: "Test Turtle", icon: "🐢" },
  { id: "HoneyBadger", label: "Honey Badger", icon: "🦡" },
  { id: "FirewallRhino", label: "Firewall Rhino", icon: "🦏" },
  { id: "ArcadeRex", label: "Arcade Rex", icon: "🦖" },
  { id: "LoopParrot", label: "Loop Parrot", icon: "🦜" },
];
