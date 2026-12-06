import { useState, type ReactNode } from 'react';
import { Link, NavLink, Outlet } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Plus, LayoutGrid, GraduationCap, Coins, LogOut, ArrowLeft, Menu, X, Tags, Bot, UserCircle2, Sparkles, Network, FlaskConical, Video, BookOpen, FileVideo, ListVideo, Clapperboard } from 'lucide-react';
import ActiveRunBanner from './ActiveRunBanner';
import ThemeSwitcher from './ThemeSwitcher';
import LanguageSwitcher from './LanguageSwitcher';
import { useAuth } from '../auth/AuthContext';

// Studio is opened from human-os-web/human-os-enterprise (usually in a new
// tab), but users who land here directly (bookmark, typed URL, refresh after
// closing the origin tab) have no way back without this. Only Consumer and
// HRAdmin personas reach Studio (canAuthorCourses gate), so the origin app
// is one of these two depending on whether the account belongs to a tenant.
const HUMAN_OS_WEB_URL = import.meta.env.VITE_HUMAN_OS_WEB_URL ?? 'http://localhost:5178';
const HUMAN_OS_ENTERPRISE_URL = import.meta.env.VITE_HUMAN_OS_ENTERPRISE_URL ?? 'http://localhost:5179';

export default function Layout() {
  const { t } = useTranslation();
  const { user, logout } = useAuth();
  const [sidebarOpen, setSidebarOpen] = useState(false);
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [identityModalOpen, setIdentityModalOpen] = useState(false);
  // Legacy NGO-membership fallback only — the launch session JWT (user.*)
  // always carries the real, current tenant/company claims and must win
  // whenever present (2026-10-06: these used to take priority and could
  // show a previous session's tenant after the inherited values got stuck
  // in sessionStorage, making Studio look like it had a hardcoded tenant).
  const inheritedTenantId = sessionStorage.getItem('humanos.studio.inheritedTenantId');
  const inheritedTenantName = sessionStorage.getItem('humanos.studio.inheritedTenantName');
  const backToMainAppUrl = user?.returnUrl ?? (user?.tenantId ? HUMAN_OS_ENTERPRISE_URL : HUMAN_OS_WEB_URL);
  const backToAppName = user?.tenantName || inheritedTenantName || user?.sourceApplication;
  const backToAppLabel = backToAppName ? t('nav.backToApp', { appName: backToAppName }) : t('nav.backToHumanOS');
  // Tec de Monterrey demo partnership (2026-11-30): shows their logo + a
  // "DEMO" badge in the header so this pilot session is visually identifiable
  // for the client, without affecting any other tenant's Studio header.
  const isTecDeMonterrey = /tecnol[oó]gico de monterrey|\bitesm\b/i.test(backToAppName ?? '');

  return (
    <div className="min-h-full flex flex-col bg-slate-950">
      <header className="sticky top-0 z-40 border-b border-indigo-400/20 bg-slate-900/95 shadow-[0_1px_0_0_rgba(129,140,248,0.15),0_4px_24px_-4px_rgba(0,0,0,0.5)] backdrop-blur-xl">
        <div className="mx-auto flex max-w-[120rem] items-center justify-between gap-4 px-4 py-3 sm:px-6">
          <div className="flex items-center gap-3">
            {/* Mobile hamburger (opens drawer) */}
            <button
              type="button"
              onClick={() => setSidebarOpen((open) => !open)}
              className="rounded-lg p-2 text-slate-400 hover:bg-white/5 hover:text-white lg:hidden"
              aria-label={sidebarOpen ? 'Close navigation' : 'Open navigation'}
            >
              {sidebarOpen ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
            </button>

            {/* Desktop collapse toggle */}
            <button
              type="button"
              onClick={() => setSidebarCollapsed((collapsed) => !collapsed)}
              className="hidden rounded-lg p-2 text-slate-400 hover:bg-white/5 hover:text-white lg:block"
              aria-label={sidebarCollapsed ? 'Expand navigation' : 'Collapse navigation'}
              title={sidebarCollapsed ? 'Expand navigation' : 'Collapse navigation'}
            >
              <Menu className="h-5 w-5" />
            </button>

            <Link to="/" className="flex items-center gap-3.5 group">
              <span className="font-black text-xl sm:text-2xl tracking-tight text-white group-hover:text-brand-300 transition-colors">
                Engrams<span className="text-brand-400">IQ</span>
              </span>
              <div className="hidden shrink-0 sm:block leading-tight border-l border-white/15 pl-3">
                <div className="flex items-center gap-1.5 whitespace-nowrap font-bold tracking-wider text-white text-xs sm:text-sm">
                  <span>STUDIO</span>
                  <Sparkles className="h-3.5 w-3.5 text-brand-400 drop-shadow-[0_0_8px_rgba(96,165,250,0.6)]" />
                </div>
                <div className="whitespace-nowrap italic text-[11px] sm:text-xs font-semibold text-brand-400">Human intelligence, strengthened by AI</div>
              </div>
            </Link>
            {/* Shows which parent app launched this session so a reviewer
                never confuses a corporate (Enterprise) course author session
                with a university/academic one — sourceAppType is set by the
                launch JWT (2026-11-10). */}
            {(user?.sourceAppType === 'Enterprise' || user?.sourceAppType === 'University') && (
              <span className="hidden sm:inline-flex items-center rounded-full border border-brand-400/30 bg-brand-500/10 px-2.5 py-1 text-[10px] font-bold uppercase tracking-wider text-brand-300">
                {user.sourceAppType === 'Enterprise' ? t('nav.modeEnterprise') : t('nav.modeUniversity')}
              </span>
            )}
          </div>

          <nav className="hidden">
            <NavLink
              to="/catalog"
              end
              className={({ isActive }) =>
                `flex items-center gap-1.5 rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
                  isActive ? 'bg-white/10 text-white' : 'text-slate-400 hover:text-white hover:bg-white/5'
                }`
              }
            >
              <LayoutGrid className="h-4 w-4 text-sky-400" />
              {t('nav.catalog')}
            </NavLink>
            <NavLink
              to="/programs"
              className={({ isActive }) =>
                `flex items-center gap-1.5 rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
                  isActive ? 'bg-white/10 text-white' : 'text-slate-400 hover:text-white hover:bg-white/5'
                }`
              }
            >
              <GraduationCap className="h-4 w-4 text-violet-400" />
              {t('nav.programs')}
            </NavLink>
            {user?.sourceAppType !== 'Enterprise' && (
              <NavLink
                to="/costs"
                className={({ isActive }) =>
                  `flex items-center gap-1.5 rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
                    isActive ? 'bg-white/10 text-white' : 'text-slate-400 hover:text-white hover:bg-white/5'
                  }`
                }
              >
                <Coins className="h-4 w-4 text-amber-400" />
                {t('nav.costs')}
              </NavLink>
            )}
            <NavLink
              to="/structured-learning-topics"
              className={({ isActive }) =>
                `flex items-center gap-1.5 rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
                  isActive ? 'bg-white/10 text-white' : 'text-slate-400 hover:text-white hover:bg-white/5'
                }`
              }
            >
              <LayoutGrid className="h-4 w-4 text-emerald-400" />
              {t('nav.structuredLearningTopics')}
            </NavLink>
          </nav>

          <div className="flex items-center gap-1 sm:gap-2">
            {isTecDeMonterrey && (
              <div className="hidden shrink-0 items-center gap-2 whitespace-nowrap rounded-xl bg-[#fff] px-2.5 py-1.5 shadow-md shadow-black/20 sm:flex">
                <img
                  src="/TecDeMonterreyLogo.png"
                  alt="Tecnológico de Monterrey"
                  className="h-7 w-7"
                />
                <span className="inline-flex items-center rounded-full bg-amber-500 px-2 py-0.5 text-[10px] font-black uppercase tracking-wider text-white">
                  Demo
                </span>
              </div>
            )}
            <a
              href={backToMainAppUrl}
              title={backToAppLabel}
              className="flex max-w-[11rem] items-center gap-1.5 whitespace-nowrap rounded-lg px-2 py-2 text-xs font-medium text-slate-400 transition-colors hover:bg-white/5 hover:text-white"
            >
              <ArrowLeft className="h-4 w-4 flex-shrink-0" />
              <span className="hidden truncate md:inline">{backToAppLabel}</span>
            </a>
            <LanguageSwitcher />
            <span className="hidden sm:block">
              <ThemeSwitcher />
            </span>
            {user && (
              <button
                type="button"
                onClick={() => setIdentityModalOpen(true)}
                title={t('common.viewIdentityTitle')}
                className="hidden items-center gap-1.5 rounded-lg px-2 py-2 text-violet-400 transition-colors hover:bg-violet-500/10 hover:text-violet-300 sm:flex"
              >
                <UserCircle2 className="h-5 w-5" />
              </button>
            )}
            {user && (
              <button
                type="button"
                onClick={() => void logout()}
                title={user.email}
                className="flex items-center gap-1.5 rounded-lg px-2 py-2 text-xs font-medium text-slate-400 transition-colors hover:bg-white/5 hover:text-white"
              >
                <span className="hidden md:inline max-w-[10rem] truncate">{user.email}</span>
                <LogOut className="h-4 w-4" />
              </button>
            )}
          </div>
        </div>
      </header>

      <aside className={`fixed inset-y-0 left-0 z-50 border-r border-indigo-500/10 bg-gradient-to-b from-[#15132d] via-[#120f28] to-[#0d0b20]/95 px-4 py-5 shadow-[4px_0_24px_-8px_rgba(0,0,0,0.5)] backdrop-blur-xl transition-all duration-200 lg:top-[65px] lg:h-[calc(100vh-65px)] lg:translate-x-0 ${sidebarCollapsed ? 'w-20' : 'w-64'} ${sidebarOpen ? 'translate-x-0' : '-translate-x-full'}`}>
        <div className="flex items-center justify-between pb-3 lg:hidden">
          <div className="flex items-center gap-2.5">
            <span className="font-black text-lg tracking-tight text-[#fff]">
              Engrams<span className="text-brand-400">IQ</span>
            </span>
            <div className="flex items-center gap-1.5 font-bold text-xs tracking-wider text-[#fff] border-l border-white/15 pl-2">
              <span>STUDIO</span>
              <Sparkles className="h-3 w-3 text-brand-400" />
            </div>
          </div>
          <button type="button" onClick={() => setSidebarOpen(false)} className="rounded-lg p-1.5 text-slate-400 hover:bg-white/5 hover:text-white">
            <X className="h-5 w-5" />
          </button>
        </div>

        <nav className="space-y-1">
          <SidebarLink collapsed={sidebarCollapsed} to="/catalog" end label={t('nav.catalog')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><LayoutGrid className="h-5 w-5" /></SidebarLink>
          {/* Academic Learning Catalog is only for individual/academic
              learners — Enterprise (corporate employee) and University
              (student) launches must never offer it (2026-11-10). */}
          {user?.sourceAppType !== 'Enterprise' && user?.sourceAppType !== 'University' && (
            <SidebarLink collapsed={sidebarCollapsed} to="/academic-learning-catalog" label={t('nav.academicLearningCatalog')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><BookOpen className="h-5 w-5" /></SidebarLink>
          )}
          <SidebarLink collapsed={sidebarCollapsed} to="/programs" label={t('nav.programs')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><GraduationCap className="h-5 w-5" /></SidebarLink>
          <SidebarLink collapsed={sidebarCollapsed} to="/program-entities" label={t('nav.programEntities')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><Network className="h-5 w-5" /></SidebarLink>
          {user?.sourceAppType !== 'Enterprise' && (
            <SidebarLink collapsed={sidebarCollapsed} to="/costs" label={t('nav.costs')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><Coins className="h-5 w-5" /></SidebarLink>
          )}
          <SidebarLink collapsed={sidebarCollapsed} to="/structured-learning-topics" label={t('nav.structuredLearningTopics')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><Tags className="h-5 w-5" /></SidebarLink>
          <SidebarLink collapsed={sidebarCollapsed} to="/ai-agents" label={t('nav.aiAgents')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><Bot className="h-5 w-5" /></SidebarLink>
          <SidebarLink collapsed={sidebarCollapsed} to="/video-productions" label={t('nav.videoProductions')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><Video className="h-5 w-5" /></SidebarLink>
          <SidebarLink collapsed={sidebarCollapsed} to="/videos-in-progress" label={t('nav.videosInProgress')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><ListVideo className="h-5 w-5" /></SidebarLink>
          <SidebarLink collapsed={sidebarCollapsed} to="/courses-from-videos" label={t('nav.videoCourses')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><Clapperboard className="h-5 w-5" /></SidebarLink>
          <SidebarLink collapsed={sidebarCollapsed} to="/labs" label={t('nav.labs')} color="text-indigo-400" activeColor="bg-gradient-to-r from-indigo-500 to-violet-500 shadow-md shadow-indigo-500/30" onNavigate={() => setSidebarOpen(false)}><FlaskConical className="h-5 w-5" /></SidebarLink>
        </nav>
        <div className="mt-8 rounded-2xl border border-[#2a2752] bg-[#1b1838] p-3 pt-4 shadow-inner">
          {!sidebarCollapsed && <p className="px-2 pb-1 text-[10px] font-semibold uppercase tracking-[0.18em] text-indigo-300/70">Create</p>}
          <div className="mt-2 space-y-2">
            <NewLearningPathButton collapsed={sidebarCollapsed} onNavigate={() => setSidebarOpen(false)} />
            <NewLearningFromVideoButton collapsed={sidebarCollapsed} onNavigate={() => setSidebarOpen(false)} />
            {user?.sourceAppType !== 'Enterprise' && user?.sourceAppType !== 'University' && (
              <NewAcademicLearningButton collapsed={sidebarCollapsed} onNavigate={() => setSidebarOpen(false)} />
            )}
          </div>
        </div>
      </aside>
      {sidebarOpen && <button type="button" aria-label="Close navigation" onClick={() => setSidebarOpen(false)} className="fixed inset-0 z-40 bg-black/50 lg:hidden" />}

      <main className={`relative flex-1 transition-all duration-200 ${sidebarCollapsed ? 'lg:pl-20' : 'lg:pl-64'}`}>
        <ActiveRunBanner />
        <div className="mx-auto max-w-[120rem]"><Outlet /></div>
      </main>

      <footer className="border-t border-white/10 bg-slate-950 py-6 text-center text-xs text-slate-500">
        {t('nav.footer')}
      </footer>

      {identityModalOpen && user && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 px-4" onClick={() => setIdentityModalOpen(false)}>
          <div className="w-full max-w-md rounded-2xl border border-white/10 bg-slate-900 p-6 shadow-2xl" onClick={(event) => event.stopPropagation()}>
            <div className="mb-4 flex items-center justify-between">
              <h2 className="text-sm font-semibold text-white">{t('common.identityModalTitle')}</h2>
              <button type="button" onClick={() => setIdentityModalOpen(false)} className="rounded-lg p-1 text-slate-400 hover:bg-white/5 hover:text-white" aria-label={t('common.close')}>
                <X className="h-4 w-4" />
              </button>
            </div>
            <dl className="space-y-3 text-sm">
              <div>
                <dt className="text-[11px] font-medium uppercase tracking-wider text-slate-500">{t('common.identityEmail')}</dt>
                <dd className="mt-0.5 break-all font-mono text-slate-200">{user.email}</dd>
              </div>
              <div>
                <dt className="text-[11px] font-medium uppercase tracking-wider text-slate-500">{t('common.identityOid')}</dt>
                <dd className="mt-0.5 break-all font-mono text-slate-200">{user.oid ?? '—'}</dd>
              </div>
              <div>
                <dt className="text-[11px] font-medium uppercase tracking-wider text-slate-500">{t('common.identityTenantId')}</dt>
                <dd className="mt-0.5 break-all font-mono text-slate-200">{user.tenantId ?? inheritedTenantId ?? '—'}</dd>
              </div>
              <div>
                <dt className="text-[11px] font-medium uppercase tracking-wider text-slate-500">{t('common.identityTenantCompany')}</dt>
                <dd className="mt-0.5 text-slate-200">{user.tenantName ?? inheritedTenantName ?? t('common.individualAccount')}</dd>
              </div>
              <div>
                <dt className="text-[11px] font-medium uppercase tracking-wider text-slate-500">{t('common.identityBackTo')}</dt>
                <dd className="mt-0.5 break-all font-mono text-slate-200">{backToMainAppUrl}</dd>
              </div>
            </dl>
          </div>
        </div>
      )}
    </div>
  );
}

function SidebarLink({
  to,
  end,
  label,
  collapsed,
  color,
  activeColor,
  onNavigate,
  children,
}: {
  to: string;
  end?: boolean;
  label: string;
  collapsed?: boolean;
  color: string;
  activeColor: string;
  onNavigate: () => void;
  children: ReactNode;
}) {
  return (
    <NavLink
      to={to}
      end={end}
      onClick={onNavigate}
      title={collapsed ? label : undefined}
      className={({ isActive }) => `group flex items-center rounded-xl px-3 py-3 text-sm font-medium transition-colors ${collapsed ? 'justify-center' : 'gap-3'} ${isActive ? `${activeColor} text-[#fff]` : 'text-[#cbd5e1] hover:bg-white/5 hover:text-[#fff]'}`}
    >
      {({ isActive }) => (
        <>
          <span className={`${isActive ? 'text-[#fff]' : color} transition-transform group-hover:scale-110`}>{children}</span>
          {!collapsed && <span>{label}</span>}
        </>
      )}
    </NavLink>
  );
}

/** Single direct CTA button to create a new learning path (no dropdown needed) */
function NewLearningPathButton({
  collapsed = false,
  onNavigate,
}: {
  collapsed?: boolean;
  onNavigate?: () => void;
}) {
  const { t } = useTranslation();

  if (collapsed) {
    return (
      <Link
        to="/new-structured-learning"
        onClick={onNavigate}
        title={t('nav.newCapability')}
        className="group flex h-11 w-11 mx-auto items-center justify-center rounded-xl bg-gradient-to-r from-indigo-600 to-violet-600 text-white shadow-lg shadow-indigo-500/25 transition-all hover:scale-105 hover:shadow-indigo-500/40 active:scale-[0.98]"
      >
        <Plus className="h-5 w-5 transition-transform duration-200 group-hover:rotate-90" strokeWidth={2.5} />
      </Link>
    );
  }

  return (
    <Link
      to="/new-structured-learning"
      onClick={onNavigate}
      title={t('nav.newCapability')}
      className="group flex w-full items-center justify-center gap-2.5 rounded-xl bg-gradient-to-r from-indigo-600 to-violet-600 py-3 px-4 text-sm font-semibold text-white shadow-lg shadow-indigo-500/25 transition-all hover:scale-[1.02] hover:shadow-indigo-500/40 active:scale-[0.98]"
    >
      <Plus className="h-4.5 w-4.5 transition-transform duration-200 group-hover:rotate-90" strokeWidth={2.5} />
      <span className="tracking-wide">{t('nav.newCapability')}</span>
    </Link>
  );
}

/** Direct CTA button for "Create Knowledge from Video" — the video-sourced
 * Structured Learning flow (upload MP4 → Azure AI Video Indexer → real
 * frames + transcript synced into Engrams), completely separate from the
 * traditional PDF-based "New learning path" flow. */
function NewLearningFromVideoButton({
  collapsed = false,
  onNavigate,
}: {
  collapsed?: boolean;
  onNavigate?: () => void;
}) {
  const { t } = useTranslation();

  if (collapsed) {
    return (
      <Link
        to="/new-learning-from-video"
        onClick={onNavigate}
        title={t('nav.newLearningFromVideo', 'Create Knowledge from Video')}
        className="group flex h-11 w-11 mx-auto items-center justify-center rounded-xl bg-gradient-to-r from-sky-600 to-blue-600 text-white shadow-lg shadow-sky-500/25 transition-all hover:scale-105 hover:shadow-sky-500/40 active:scale-[0.98]"
      >
        <FileVideo className="h-5 w-5 transition-transform duration-200 group-hover:scale-110" strokeWidth={2.2} />
      </Link>
    );
  }

  return (
    <Link
      to="/new-learning-from-video"
      onClick={onNavigate}
      title={t('nav.newLearningFromVideo', 'Create Knowledge from Video')}
      className="group flex w-full items-center justify-center gap-2.5 rounded-xl bg-gradient-to-r from-sky-600 to-blue-600 py-3 px-4 text-sm font-semibold text-white shadow-lg shadow-sky-500/25 transition-all hover:scale-[1.02] hover:shadow-sky-500/40 active:scale-[0.98]"
    >
      <FileVideo className="h-4.5 w-4.5 transition-transform duration-200 group-hover:scale-110" strokeWidth={2.2} />
      <span className="tracking-wide">{t('nav.newLearningFromVideo', 'Create Knowledge from Video')}</span>
    </Link>
  );
}

/** Direct CTA button for New Academic Learning (K-12 & Academic Courses) */
function NewAcademicLearningButton({
  collapsed = false,
  onNavigate,
}: {
  collapsed?: boolean;
  onNavigate?: () => void;
}) {
  const { t } = useTranslation();

  if (collapsed) {
    return (
      <Link
        to="/new-academic-learning"
        onClick={onNavigate}
        title={t('nav.newAcademicLearning', 'New Academic Learning')}
        className="group flex h-11 w-11 mx-auto items-center justify-center rounded-xl bg-gradient-to-r from-emerald-600 to-teal-600 text-white shadow-lg shadow-emerald-600/25 transition-all hover:scale-105 hover:shadow-emerald-600/40 active:scale-[0.98]"
      >
        <GraduationCap className="h-5 w-5 transition-transform duration-200 group-hover:scale-110" strokeWidth={2.2} />
      </Link>
    );
  }

  return (
    <Link
      to="/new-academic-learning"
      onClick={onNavigate}
      title={t('nav.newAcademicLearning', 'New Academic Learning')}
      className="group flex w-full items-center justify-center gap-2.5 rounded-xl bg-gradient-to-r from-emerald-600 to-teal-600 py-3 px-4 text-sm font-semibold text-white shadow-lg shadow-emerald-600/25 transition-all hover:scale-[1.02] hover:shadow-emerald-600/40 active:scale-[0.98]"
    >
      <GraduationCap className="h-4.5 w-4.5 transition-transform duration-200 group-hover:scale-110" strokeWidth={2.2} />
      <span className="tracking-wide">{t('nav.newAcademicLearning', 'New Academic Learning')}</span>
    </Link>
  );
}
