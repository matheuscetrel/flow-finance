import { lazy, Suspense, useCallback, useEffect, useState } from 'react'
import type { FormEvent, ReactNode } from 'react'
import {
  ApiError,
  apiRequest,
  apiRequestWithSession,
  type Company,
} from './api'
import { CashFlowPage, ExpensesPage, PartiesPage, RevenuesPage } from './FinancePages'
import { DashboardPage } from './DashboardPage'
import { ProfessionalClosingsPage } from './ProfessionalClosingsPage'
import { LegacyPaymentReviewsPage } from './LegacyPaymentReviewsPage'
import { ProfessionalsPage } from './ProfessionalPages'
import { FinancialCyclesPage } from './FinancialCyclesPage'
import { FinancialSetupPage } from './FinancialSetupPage'
import './App.css'

const InvoiceImportPage = lazy(() =>
  import('./InvoiceImportPage').then((module) => ({ default: module.InvoiceImportPage })),
)

type Page =
  | 'dashboard'
  | 'companies'
  | 'clients'
  | 'suppliers'
  | 'setup'
  | 'revenues'
  | 'expenses'
  | 'cashflow'
  | 'cycles'
  | 'professionals'
  | 'closings'
  | 'legacyPayments'
  | 'invoices'

type NavItem = {
  label: string
  page: Page
  icon: string
  group: string
}

type InstallPromptEvent = Event & {
  prompt: () => Promise<void>
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed'; platform: string }>
}

const navigation: NavItem[] = [
  { label: 'Visão geral', page: 'dashboard', icon: 'grid', group: 'INÍCIO' },
  { label: 'Receitas', page: 'revenues', icon: 'arrow-down', group: 'FINANCEIRO' },
  { label: 'Despesas', page: 'expenses', icon: 'arrow-up', group: 'FINANCEIRO' },
  { label: 'Fluxo de caixa', page: 'cashflow', icon: 'chart', group: 'FINANCEIRO' },
  { label: 'Fechamentos por cliente', page: 'cycles', icon: 'calendar', group: 'FINANCEIRO' },
  { label: 'Importar NFS-e', page: 'invoices', icon: 'file', group: 'FINANCEIRO' },
  { label: 'Profissionais', page: 'professionals', icon: 'users', group: 'EQUIPE' },
  { label: 'Fechamento mensal', page: 'closings', icon: 'calendar', group: 'EQUIPE' },
  { label: 'Pagamentos antigos', page: 'legacyPayments', icon: 'history', group: 'EQUIPE' },
  { label: 'Empresas', page: 'companies', icon: 'building', group: 'CADASTROS' },
  { label: 'Clientes', page: 'clients', icon: 'user', group: 'CADASTROS' },
  { label: 'Fornecedores', page: 'suppliers', icon: 'store', group: 'CADASTROS' },
  { label: 'Contratos e regras', page: 'setup', icon: 'settings', group: 'CADASTROS' },
]

const mobileNavigation = navigation.filter((item) =>
  ['dashboard', 'revenues', 'expenses', 'cycles'].includes(item.page),
)

const pageTitles: Record<Page, string> = {
  dashboard: 'Visão geral',
  companies: 'Empresas',
  clients: 'Clientes',
  suppliers: 'Fornecedores',
  setup: 'Contratos e regras',
  revenues: 'Receitas',
  expenses: 'Despesas',
  cashflow: 'Fluxo de caixa',
  cycles: 'Fechamentos por cliente',
  professionals: 'Profissionais',
  closings: 'Fechamento mensal',
  legacyPayments: 'Pagamentos antigos',
  invoices: 'Importar NFS-e',
}

function NavigationIcon({ name }: { name: string }) {
  const paths: Record<string, ReactNode> = {
    grid: <><rect x="3" y="3" width="7" height="7" rx="1" /><rect x="14" y="3" width="7" height="7" rx="1" /><rect x="3" y="14" width="7" height="7" rx="1" /><rect x="14" y="14" width="7" height="7" rx="1" /></>,
    'arrow-down': <><path d="M12 3v13" /><path d="m7 11 5 5 5-5" /><path d="M5 21h14" /></>,
    'arrow-up': <><path d="M12 21V8" /><path d="m7 13 5-5 5 5" /><path d="M5 3h14" /></>,
    chart: <><path d="M3 3v18h18" /><path d="m7 14 4-4 4 3 6-7" /></>,
    file: <><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" /><path d="M14 2v6h6" /><path d="M8 13h8M8 17h8" /></>,
    users: <><path d="M16 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" /><circle cx="10" cy="7" r="4" /><path d="M20 21v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75" /></>,
    calendar: <><rect x="3" y="4" width="18" height="17" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /><path d="m9 16 2 2 4-4" /></>,
    history: <><path d="M3 12a9 9 0 1 0 2.64-6.36L3 8" /><path d="M3 3v5h5" /><path d="M12 7v5l3 2" /></>,
    building: <><rect x="4" y="3" width="16" height="18" rx="2" /><path d="M9 21v-4h6v4M8 7h1m6 0h1M8 11h1m6 0h1" /></>,
    user: <><circle cx="12" cy="8" r="4" /><path d="M5 21a7 7 0 0 1 14 0" /></>,
    store: <><path d="m3 9 2-6h14l2 6" /><path d="M5 9v12h14V9M3 9a3 3 0 0 0 6 0 3 3 0 0 0 6 0 3 3 0 0 0 6 0" /></>,
    settings: <><circle cx="12" cy="12" r="3" /><path d="m19.4 15 .1.1 1.4 1.1-1.4 2.4-1.7-.7a7.5 7.5 0 0 1-1.5.9l-.3 1.8h-2.8l-.3-1.8a7.5 7.5 0 0 1-1.5-.9l-1.7.7-1.4-2.4 1.4-1.1a7.8 7.8 0 0 1 0-1.8l-1.4-1.1 1.4-2.4 1.7.7a7.5 7.5 0 0 1 1.5-.9l.3-1.8h2.8l.3 1.8a7.5 7.5 0 0 1 1.5.9l1.7-.7 1.4 2.4-1.4 1.1a7.8 7.8 0 0 1 0 1.8Z" /></>,
  }

  return <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths[name]}</svg>
}

function App() {
  const [token, setToken] = useState(localStorage.getItem('flowfinance.token') ?? '')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [loginError, setLoginError] = useState('')
  const [mustChangePassword, setMustChangePassword] = useState(false)
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [isLoggingIn, setIsLoggingIn] = useState(false)
  const [page, setPage] = useState<Page>('dashboard')
  const [companies, setCompanies] = useState<Company[]>([])
  const [listError, setListError] = useState('')
  const [isLoading, setIsLoading] = useState(false)
  const [showForm, setShowForm] = useState(false)
  const [name, setName] = useState('')
  const [tradeName, setTradeName] = useState('')
  const [taxId, setTaxId] = useState('')
  const [active, setActive] = useState(true)
  const [formError, setFormError] = useState('')
  const [isSaving, setIsSaving] = useState(false)
  const [editingCompany, setEditingCompany] = useState<Company | null>(null)
  const [isOnline, setIsOnline] = useState(navigator.onLine)
  const [installPrompt, setInstallPrompt] = useState<InstallPromptEvent | null>(null)
  const [isInstalled, setIsInstalled] = useState(
    window.matchMedia('(display-mode: standalone)').matches,
  )
  const [mobileMoreOpen, setMobileMoreOpen] = useState(false)

  const logout = useCallback(() => {
    localStorage.removeItem('flowfinance.token')
    setToken('')
    setCompanies([])
    setPassword('')
    setMustChangePassword(false)
    setNewPassword('')
    setConfirmPassword('')
  }, [])

  const handleUnauthorized = useCallback(() => {
    logout()
    setLoginError('Sua sessão expirou. Entre novamente.')
  }, [logout])

  const fetchCompanies = useCallback(async () => {
    setIsLoading(true)
    setListError('')
    try {
      setCompanies(await apiRequestWithSession<Company[]>('/api/companies', token, handleUnauthorized))
    } catch (error) {
      if (!(error instanceof ApiError && error.status === 401)) {
        setListError(error instanceof Error ? error.message : 'Não foi possível carregar as empresas.')
      }
    } finally {
      setIsLoading(false)
    }
  }, [handleUnauthorized, token])

  useEffect(() => {
    if (token) void fetchCompanies()
  }, [fetchCompanies, token])

  useEffect(() => {
    const updateOnlineStatus = () => setIsOnline(navigator.onLine)
    const handleInstallPrompt = (event: Event) => {
      event.preventDefault()
      setInstallPrompt(event as InstallPromptEvent)
    }
    const handleInstalled = () => {
      setInstallPrompt(null)
      setIsInstalled(true)
    }
    window.addEventListener('online', updateOnlineStatus)
    window.addEventListener('offline', updateOnlineStatus)
    window.addEventListener('beforeinstallprompt', handleInstallPrompt)
    window.addEventListener('appinstalled', handleInstalled)
    return () => {
      window.removeEventListener('online', updateOnlineStatus)
      window.removeEventListener('offline', updateOnlineStatus)
      window.removeEventListener('beforeinstallprompt', handleInstallPrompt)
      window.removeEventListener('appinstalled', handleInstalled)
    }
  }, [])

  function storeSession(sessionToken: string) {
    localStorage.setItem('flowfinance.token', sessionToken)
    setToken(sessionToken)
    setPassword('')
    setNewPassword('')
    setConfirmPassword('')
    setMustChangePassword(false)
  }

  function cancelPasswordChange() {
    setMustChangePassword(false)
    setPassword('')
    setNewPassword('')
    setConfirmPassword('')
    setLoginError('')
  }

  async function handleLogin(event: FormEvent) {
    event.preventDefault()
    setLoginError('')
    setIsLoggingIn(true)
    try {
      const data = await apiRequest<{ token: string | null; mustChangePassword: boolean }>('/api/auth/login', '', {
        method: 'POST',
        body: JSON.stringify({ email, password }),
      })
      if (data.mustChangePassword) {
        localStorage.removeItem('flowfinance.token')
        setMustChangePassword(true)
      } else if (data.token) {
        storeSession(data.token)
      } else {
        setLoginError('Não foi possível iniciar a sessão. Tente novamente.')
      }
    } catch (error) {
      setLoginError(error instanceof Error ? error.message : 'Não foi possível conectar à API.')
    } finally {
      setIsLoggingIn(false)
    }
  }

  async function handleInitialPasswordChange(event: FormEvent) {
    event.preventDefault()
    setLoginError('')
    if (newPassword !== confirmPassword) {
      setLoginError('As duas senhas precisam ser iguais.')
      return
    }
    if ([...newPassword].length < 16 || new TextEncoder().encode(newPassword).length > 72) {
      setLoginError('Use uma senha de pelo menos 16 caracteres e no máximo 72 bytes.')
      return
    }

    setIsLoggingIn(true)
    try {
      const data = await apiRequest<{ token: string }>('/api/auth/change-initial-password', '', {
        method: 'POST',
        body: JSON.stringify({ email, currentPassword: password, newPassword }),
      })
      if (!data.token) throw new Error('Não foi possível iniciar a sessão. Entre novamente.')
      storeSession(data.token)
    } catch (error) {
      if (error instanceof ApiError && (error.status === 401 || error.status === 409)) {
        cancelPasswordChange()
      }
      setLoginError(error instanceof Error ? error.message : 'Não foi possível alterar a senha.')
    } finally {
      setIsLoggingIn(false)
    }
  }

  async function installApp() {
    if (!installPrompt) return
    await installPrompt.prompt()
    const choice = await installPrompt.userChoice
    if (choice.outcome === 'accepted') setInstallPrompt(null)
  }

  async function saveCompany(event: FormEvent) {
    event.preventDefault()
    setFormError('')
    setIsSaving(true)
    const isEditing = editingCompany !== null

    try {
      await apiRequestWithSession<Company>(
        isEditing ? `/api/companies/${editingCompany.id}` : '/api/companies',
        token,
        handleUnauthorized,
        {
          method: isEditing ? 'PUT' : 'POST',
          body: JSON.stringify({ name, tradeName, taxId, active }),
        },
      )
      setName('')
      setTradeName('')
      setTaxId('')
      setActive(true)
      setShowForm(false)
      setEditingCompany(null)
      await fetchCompanies()
    } catch (error) {
      setFormError(error instanceof Error ? error.message : 'Não foi possível salvar a empresa.')
    } finally {
      setIsSaving(false)
    }
  }

  function openCreateForm() {
    setEditingCompany(null)
    setName('')
    setTradeName('')
    setTaxId('')
    setActive(true)
    setFormError('')
    setShowForm(true)
  }

  function openEditForm(company: Company) {
    setEditingCompany(company)
    setName(company.name)
    setTradeName(company.tradeName ?? '')
    setTaxId(company.taxId ?? '')
    setActive(company.active)
    setFormError('')
    setShowForm(true)
  }

  function closeForm() {
    if (isSaving) return
    setShowForm(false)
    setEditingCompany(null)
  }

  function navigate(nextPage: string) {
    setPage(nextPage as Page)
    setMobileMoreOpen(false)
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  if (!token) {
    return (
      <main className="login-screen">
        <div className="login-brand">
          <div className="brand-symbol">MF</div>
          <span>MB FLOW <b>FINANCE</b></span>
        </div>
        <section className="login-panel">
          <div className="login-art" aria-hidden="true">
            <div className="art-orbit orbit-one" /><div className="art-orbit orbit-two" />
            <div className="art-logo">MF</div>
            <div className="art-caption"><span>FINANÇAS COM CLAREZA</span><strong>Um só lugar.<br />Todo o controle.</strong></div>
          </div>
          <div className="login-content">
            <p className="eyebrow">{mustChangePassword ? 'PRIMEIRO ACESSO' : 'BEM-VINDO DE VOLTA'}</p>
            {mustChangePassword ? (
              <>
                <h1>Crie sua nova senha</h1>
                <p className="page-lead">Troque a senha inicial para acessar o sistema.</p>
                <form onSubmit={handleInitialPasswordChange} className="login-form">
                  <label>E-mail
                    <input type="email" value={email} autoComplete="username" readOnly />
                  </label>
                  <label>Nova senha (16 caracteres ou mais)
                    <input type="password" value={newPassword} autoComplete="new-password" disabled={isLoggingIn} required
                      onChange={(event) => setNewPassword(event.target.value)} />
                  </label>
                  <label>Confirme a nova senha
                    <input type="password" value={confirmPassword} autoComplete="new-password" disabled={isLoggingIn} required
                      onChange={(event) => setConfirmPassword(event.target.value)} />
                  </label>
                  {!isOnline && <p className="alert alert-warning">Sem conexão com o servidor.</p>}
                  {loginError && <p className="alert alert-error" role="alert">{loginError}</p>}
                  <button className="button button-primary button-full" type="submit" disabled={isLoggingIn || !isOnline}>
                    {isLoggingIn ? 'Salvando...' : 'Salvar senha e entrar'}
                  </button>
                  <button className="button button-full" type="button" onClick={cancelPasswordChange} disabled={isLoggingIn}>
                    Voltar para o login
                  </button>
                </form>
              </>
            ) : (
              <>
                <h1>Acesse sua conta</h1>
                <p className="page-lead">Entre para acompanhar as finanças do grupo.</p>
                <form onSubmit={handleLogin} className="login-form">
                  <label>E-mail
                    <input value={email} onChange={(event) => setEmail(event.target.value)} type="email" autoComplete="username" disabled={isLoggingIn} required />
                  </label>
                  <label>Senha
                    <input value={password} onChange={(event) => setPassword(event.target.value)} type="password" autoComplete="current-password" disabled={isLoggingIn} required />
                  </label>
                  {!isOnline && <p className="alert alert-warning">Sem conexão com o servidor. O acesso exige internet.</p>}
                  {loginError && <p className="alert alert-error" role="alert">{loginError}</p>}
                  <button className="button button-primary button-full" type="submit" disabled={isLoggingIn || !isOnline}>
                    {isLoggingIn ? 'Entrando...' : 'Entrar no Flow Finance'}
                  </button>
                </form>
              </>
            )}
            <p className="login-footnote"><span className="secure-dot" /> Acesso privado e protegido</p>
          </div>
        </section>
        <footer className="login-footer">MB FLOW FINANCE <span>·</span> Gestão financeira do grupo</footer>
      </main>
    )
  }

  const groupedNavigation = [...new Set(navigation.map((item) => item.group))]

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">
          <div className="brand-symbol">MF</div>
          <div><strong>MB FLOW</strong><span>FINANCE</span></div>
        </div>
        <div className="workspace-switcher">
          <span className="workspace-avatar">MB</span>
          <span><strong>Grupo MB Flow</strong><small>Workspace financeiro</small></span>
          <span className="workspace-chevron">⌄</span>
        </div>
        <nav className="sidebar-navigation" aria-label="Navegação principal">
          {groupedNavigation.map((group) => (
            <div className="nav-group" key={group}>
              <p>{group}</p>
              {navigation.filter((item) => item.group === group).map((item) => (
                <button key={item.page} className={`side-link${page === item.page ? ' selected' : ''}`}
                  aria-current={page === item.page ? 'page' : undefined} onClick={() => navigate(item.page)}>
                  <NavigationIcon name={item.icon} /><span>{item.label}</span>
                  {item.page === 'invoices' && <span className="nav-new">NOVO</span>}
                </button>
              ))}
            </div>
          ))}
        </nav>
        <div className="sidebar-bottom">
          <div className="sidebar-sync"><span className={`connection-dot${isOnline ? '' : ' offline'}`} />
            <span>{isOnline ? 'Conectado ao servidor' : 'Sem conexão'}</span></div>
          <button className="profile-button" onClick={logout}>
            <span className="profile-avatar">AD</span>
            <span><strong>Administrador</strong><small>Conta local</small></span>
            <span className="logout-glyph" aria-hidden="true">↪</span>
          </button>
        </div>
      </aside>

      <div className="app-main">
        <header className="app-topbar">
          <div className="breadcrumbs"><span>MB FLOW</span><i>/</i><strong>{pageTitles[page]}</strong></div>
          <div className="topbar-actions">
            <span className={`connection-pill${isOnline ? '' : ' connection-offline'}`}>
              <span className="connection-dot" />{isOnline ? 'Online' : 'Offline'}
            </span>
            {installPrompt && !isInstalled && (
              <button className="button button-install" onClick={() => void installApp()}>
                <span aria-hidden="true">↓</span> Instalar app
              </button>
            )}
            <span className="topbar-divider" />
            <span className="profile-avatar top-avatar">AD</span>
          </div>
        </header>

        {!isOnline && (
          <div className="offline-banner" role="status">
            <span className="offline-banner-icon">!</span>
            <span><strong>Conexão perdida.</strong> As operações financeiras precisam do servidor; formulários atuais permanecem na tela. Reconecte antes de salvar.</span>
          </div>
        )}

        <main className="page-content">
          {page === 'dashboard' ? (
            <DashboardPage token={token} onUnauthorized={handleUnauthorized} onNavigate={navigate} />
          ) : page === 'companies' ? (
            <>
              <header className="page-heading">
                <div><p className="eyebrow">CADASTROS</p><h1>Empresas</h1><p className="page-lead">Empresas vinculadas às movimentações financeiras.</p></div>
                <button className="button button-primary" onClick={openCreateForm}>＋ Nova empresa</button>
              </header>
              {listError && <p className="alert alert-error" role="alert">{listError}</p>}
              <section className="panel">
                <div className="panel-header"><div><h2>Empresas cadastradas</h2><p>{companies.length} registro(s)</p></div></div>
                <div className="data-table-wrap">
                  <table className="data-table">
                    <thead><tr><th>Empresa</th><th>Nome fantasia</th><th>CNPJ</th><th>Status</th><th></th></tr></thead>
                    <tbody>
                      {isLoading ? (
                        <tr><td colSpan={5} className="empty-row">Carregando empresas...</td></tr>
                      ) : companies.length === 0 ? (
                        <tr><td colSpan={5} className="empty-row">Nenhuma empresa cadastrada.</td></tr>
                      ) : companies.map((company) => (
                        <tr key={company.id}>
                          <td><strong className="person-name">{company.name}</strong></td>
                          <td>{company.tradeName || '—'}</td>
                          <td>{company.taxId || '—'}</td>
                          <td><span className={`tag ${company.active ? 'tag-green' : 'tag-muted'}`}>{company.active ? 'Ativa' : 'Inativa'}</span></td>
                          <td><button className="text-button" onClick={() => openEditForm(company)}>Editar</button></td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </section>
            </>
          ) : page === 'clients' || page === 'suppliers' ? (
            <PartiesPage kind={page} token={token} companies={companies} onUnauthorized={handleUnauthorized} />
          ) : page === 'revenues' ? (
            <RevenuesPage token={token} companies={companies} onUnauthorized={handleUnauthorized} />
          ) : page === 'expenses' ? (
            <ExpensesPage token={token} companies={companies} onUnauthorized={handleUnauthorized} />
          ) : page === 'cashflow' ? (
            <CashFlowPage token={token} companies={companies} onUnauthorized={handleUnauthorized} />
          ) : page === 'cycles' ? (
            <FinancialCyclesPage token={token} companies={companies} onUnauthorized={handleUnauthorized} />
          ) : page === 'professionals' ? (
            <ProfessionalsPage token={token} onUnauthorized={handleUnauthorized} />
          ) : page === 'closings' ? (
            <ProfessionalClosingsPage token={token} onUnauthorized={handleUnauthorized} />
          ) : page === 'legacyPayments' ? (
            <LegacyPaymentReviewsPage token={token} companies={companies} onUnauthorized={handleUnauthorized} />
          ) : page === 'setup' ? (
            <FinancialSetupPage token={token} companies={companies} onUnauthorized={handleUnauthorized} />
          ) : (
            <Suspense fallback={<p className="loading-state">Carregando importação de NFS-e...</p>}>
              <InvoiceImportPage token={token} companies={companies} onUnauthorized={handleUnauthorized} />
            </Suspense>
          )}
        </main>
      </div>

      <nav className="mobile-navigation" aria-label="Navegação móvel">
        {mobileNavigation.map((item) => (
          <button key={item.page} className={`mobile-link${page === item.page ? ' selected' : ''}`}
            aria-current={page === item.page ? 'page' : undefined} onClick={() => navigate(item.page)}>
            <NavigationIcon name={item.icon} /><span>{item.page === 'dashboard' ? 'Início' : item.page === 'closings' ? 'Equipe' : item.label}</span>
          </button>
        ))}
        <button className={`mobile-link${mobileMoreOpen ? ' selected' : ''}`} onClick={() => setMobileMoreOpen(!mobileMoreOpen)}>
          <span className="mobile-more-icon">•••</span><span>Mais</span>
        </button>
      </nav>
      {mobileMoreOpen && (
        <div className="mobile-more-backdrop" onMouseDown={() => setMobileMoreOpen(false)}>
          <section className="mobile-more-sheet" onMouseDown={(event) => event.stopPropagation()}>
            <div className="sheet-handle" />
            <h2>Mais opções</h2>
            {navigation.filter((item) => !mobileNavigation.some((primary) => primary.page === item.page)).map((item) => (
              <button className="mobile-more-link" key={item.page} onClick={() => navigate(item.page)}>
                <NavigationIcon name={item.icon} /><span>{item.label}</span><b>›</b>
              </button>
            ))}
            <button className="mobile-more-link mobile-logout" onClick={logout}><span className="logout-glyph">↪</span><span>Sair da conta</span><b>›</b></button>
          </section>
        </div>
      )}

      {showForm && page === 'companies' && (
        <div className="dialog-backdrop" onMouseDown={closeForm}>
          <section className="dialog" onMouseDown={(event) => event.stopPropagation()}>
            <div className="dialog-heading">
              <div><p className="eyebrow">CADASTROS</p><h2>{editingCompany ? 'Editar empresa' : 'Nova empresa'}</h2></div>
              <button className="icon-button" aria-label="Fechar" onClick={closeForm}>×</button>
            </div>
            <form onSubmit={saveCompany}>
              <label>Razão social<input value={name} onChange={(event) => setName(event.target.value)} required minLength={2} maxLength={160} /></label>
              <label>Nome fantasia<input value={tradeName} onChange={(event) => setTradeName(event.target.value)} maxLength={160} /></label>
              <label>CNPJ<input value={taxId} onChange={(event) => setTaxId(event.target.value)} maxLength={18} /></label>
              <label className="toggle-row"><input type="checkbox" checked={active} onChange={(event) => setActive(event.target.checked)} /><span>Empresa ativa</span></label>
              {formError && <p className="alert alert-error" role="alert">{formError}</p>}
              <div className="dialog-actions">
                <button type="button" className="button button-outline" onClick={closeForm} disabled={isSaving}>Cancelar</button>
                <button type="submit" className="button button-primary" disabled={isSaving}>{isSaving ? 'Salvando...' : 'Salvar empresa'}</button>
              </div>
            </form>
          </section>
        </div>
      )}
    </div>
  )
}

export default App
