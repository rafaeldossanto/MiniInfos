$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'TestSelection.psm1') -Force

function Assert-Selection([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

$pet = Get-TestSelection -Paths @('widget/Mascot/PetInteraction.cs', 'widget/UI/Windows/PetWindow.xaml')
Assert-Selection (($pet.Domains -join ',') -eq 'Mascot') 'Pet isolado selecionou outro domínio'
Assert-Selection (($pet.Suites -join ',') -eq 'Mascot') 'Pet isolado selecionou outro cenário visual'
Assert-Selection (-not $pet.All) 'Pet isolado virou execução completa'
Assert-Selection (((Get-TestSelection -Paths @('tests/MiniInfos.UiCheck/Mascot/Checks.cs')).Domains -join ',') -eq 'Mascot') 'Cenário isolado virou regressão completa'
Assert-Selection ((Get-TestSelection -Paths @('tests/MiniInfos.UiCheck/Support/Checks.cs')).All) 'Auxiliar compartilhado perdeu consumidores'
Assert-Selection (((Get-TestSelection -Paths @('tests/MiniInfos.UiCheck/Providers/Checks.cs')).Suites -join ',') -eq 'Providers') 'Integração visual não selecionou seu próprio cenário'

$theme = Get-TestSelection -Paths @('widget/UI/Themes/Classic.xaml')
$conversation = Get-TestSelection -Paths @('widget/UI/Windows/ConversationsWindow.xaml', 'widget/UI/Controls/ConversationView.xaml.cs')
Assert-Selection (($conversation.Domains -join ',') -eq 'Conversations' -and -not $conversation.All) 'Linhas de conversas selecionaram domínios sem vínculo'
$cardHeader = Get-TestSelection -Paths @('widget/UI/Controls/CardHeader.xaml')
Assert-Selection (($cardHeader.Domains -join ',') -eq 'Cards,Community,Conversations,Fonts,Themes' -and -not $cardHeader.All) 'Cabeçalho compartilhado perdeu consumidores'
$cardResize = Get-TestSelection -Paths @('widget/UI/Controls/CardResize.cs')
Assert-Selection (($cardResize.Domains -join ',') -eq 'Cards,Conversations' -and -not $cardResize.All) 'Redimensionamento perdeu um dos cartões'
$grid = Get-TestSelection -Paths @('widget/Settings/PageSelection.cs', 'widget/Settings/CardGridLayout.cs', 'widget/Settings/CardSettings.cs')
Assert-Selection (($grid.Domains -join ',') -eq 'Cards,Desktop,Settings' -and -not $grid.All) 'Grade perdeu seleção, persistência ou o consumidor nativo'
$language = Get-TestSelection -Paths @('widget/Localization/en.json', 'widget/Settings/LanguageChoice.cs')
Assert-Selection (($language.Domains -join ',') -eq 'Localization' -and ($language.Suites -join ',') -eq 'Localization') 'Idioma selecionou cenários não relacionados'
Assert-Selection (($theme.Suites -join ',') -eq 'Conversations,Themes') 'Tema perdeu um dos cartões que o consomem'
$banners = Get-TestSelection -Paths @('widget/Assets/athena-banner-dark.png', 'widget/Assets/athena-banner-light.png')
Assert-Selection (($banners.Domains -join ',') -eq 'Themes' -and -not $banners.All) 'Artes de Atena selecionaram outros domínios'
$community = Get-TestSelection -Paths @('widget/Community/PackageLibrary.cs')
Assert-Selection (($community.Domains -join ',') -eq 'Community,Mascot,Settings,Themes') 'Pacotes perderam consumidores ou selecionaram provedores não relacionados'

$catalog = Get-TestSelection -Paths @('tools/MiniInfos.Catalog/MiniInfos.Catalog.csproj', 'tools/MiniInfos.Catalog/CatalogBuilder.cs', 'marketplace/catalog.schema.json')
Assert-Selection (($catalog.Domains -join ',') -eq 'CatalogTool' -and -not $catalog.All) 'Ferramenta do catálogo perdeu seu domínio'

$github = Get-TestSelection -Paths @('widget/Infrastructure/Network/GitHubReleaseClient.cs')
Assert-Selection (($github.Domains -join ',') -eq 'Community,Updates') 'Cliente GitHub perdeu consumidores'

$packagesOnly = Get-TestSelection -Paths @('marketplace/packages/autor.pet/manifest.json', 'marketplace/packages/autor.pet/sprites.png')
Assert-Selection (($packagesOnly.Domains -join ',') -eq 'CatalogTool' -and $packagesOnly.Suites.Count -eq 0) 'Pacotes acionaram os testes do app'

$tail = Get-TestSelection -Paths @('widget/Infrastructure/Storage/JsonlTail.cs')
Assert-Selection (($tail.Domains -join ',') -eq 'Claude,Codex,Gemini,Kimi,Storage') 'Leitura compartilhada não incluiu todos os provedores'
$wsl = Get-TestSelection -Paths @('widget/Infrastructure/Desktop/WslDistributions.cs', 'widget/Sources/WslClaudeSources.cs', 'widget/Providers/Claude/WslClaudeHistory.cs')
Assert-Selection (($wsl.Domains -join ',') -eq 'Claude,Desktop,Sources' -and -not $wsl.All) 'Leitura WSL perdeu consumidores ou selecionou regressão completa'
$newProviders = Get-TestSelection -Paths @('widget/Providers/Kimi/KimiUsage.cs', 'widget/Providers/Gemini/GeminiResponses.cs')
Assert-Selection (($newProviders.Domains -join ',') -eq 'Gemini,Kimi' -and -not $newProviders.All) 'Kimi e Gemini selecionaram outros provedores'

$antigravity = Get-TestSelection -Paths @('widget/Providers/Antigravity/AntigravityUsage.cs', 'tests/MiniInfos.Tests/Providers/Antigravity/AntigravityUsageTests.cs')
Assert-Selection (($antigravity.Domains -join ',') -eq 'Antigravity' -and -not $antigravity.All) 'Antigravity selecionou domínios sem vínculo'
$subscriptions = Get-TestSelection -Paths @('widget/Subscriptions/BillingCycle.cs')
Assert-Selection (($subscriptions.Domains -join ',') -eq 'Desktop,Subscriptions' -and -not $subscriptions.All) 'Assinaturas perderam seu domínio ou o consumidor nativo'
$ledger = Get-TestSelection -Paths @('widget/Providers/ResponseLedger.cs')
Assert-Selection ($ledger.Domains -contains 'Antigravity') 'Livro-caixa compartilhado perdeu Antigravity'

$prefs = Get-TestSelection -Paths @('widget/Settings/Preferences.cs')
Assert-Selection ((Get-TestSelection -Paths @('widget/Settings/UsageChartLayout.cs')).Domains -contains 'Desktop') 'Posicionamento dos gráficos perdeu a interface nativa'
Assert-Selection ((Get-TestSelection -Paths @('widget/UI/Controls/UsageChart.cs')).Suites -contains 'Charts') 'Gráfico perdeu sua verificação visual focada'
Assert-Selection ($prefs.Domains -contains 'Mascot' -and $prefs.Domains -contains 'Themes') 'Preferências não incluíram seus consumidores'

$moved = Get-TestSelection -Paths @('widget/Mascot/old.cs', 'widget/Updates/new.cs')
Assert-Selection (($moved.Domains -join ',') -eq 'Mascot,Updates') 'Mudança entre domínios perdeu um dos lados'

$docs = Get-TestSelection -Paths @('README.md', 'AGENTS.md', 'LICENSE')
Assert-Selection ($docs.Domains.Count -eq 0) 'Documentação selecionou testes'
$mod = Get-TestSelection -Paths @('mod/hooks/register.ts')
Assert-Selection ($mod.Mod -and $mod.Domains.Count -eq 0) 'Mod selecionou testes do widget'
Assert-Selection ((Get-TestSelection -Paths @('.claude-plugin/marketplace.json')).Mod) 'Marketplace não selecionou o mod'
Assert-Selection ((Get-TestSelection -Paths @('.gitignore')).Domains.Count -eq 0) 'Gitignore selecionou testes'
$front = Get-TestSelection -Paths @('front/index.html', 'front/assets/athena.png')
Assert-Selection (($front.Domains -join ',') -eq 'Front' -and -not $front.All -and -not $front.Filter -and $front.Suites.Count -eq 0 -and -not $front.Mod) 'Landing page selecionou testes do app'
Assert-Selection ($front.Checks.Count -eq 1 -and $front.Checks[0].Command -eq 'npm') 'Landing page perdeu sua checagem própria'
$site = Get-TestSelection -Paths @('infra/site.yml', '.github/workflows/front-deploy.yml')
Assert-Selection (($site.Domains -join ',') -eq 'Front' -and -not $site.All) 'Infra do site selecionou testes do app'
$mixedFront = Get-TestSelection -Paths @('front/index.html', 'widget/Mascot/PetInteraction.cs')
Assert-Selection ($mixedFront.Filter -eq $pet.Filter -and ($mixedFront.Suites -join ',') -eq 'Mascot' -and $mixedFront.Checks.Count -eq 1) 'Front ampliou o filtro dos testes do app'
Assert-Selection ((Get-TestSelection -All).Checks.Count -eq 0) 'Regressão do app acionou o front sem mudanças'

$unknown = Get-TestSelection -Paths @('widget/NewFeature/NewFile.cs')
$native = Get-TestSelection -Paths @('desktop/UI/CardWindow.cs')
Assert-Selection (($native.Domains -join ',') -eq 'Desktop' -and -not $native.All -and -not $native.Filter -and $native.Checks.Count -eq 1) 'Interface nativa selecionou testes WPF'
$nativePackage = Get-TestSelection -Paths @('desktop/packaging/package.py')
Assert-Selection (($nativePackage.Domains -join ',') -eq 'DesktopPackaging' -and -not $nativePackage.All) 'Empacotamento nativo selecionou domínios sem vínculo'
Assert-Selection ($unknown.All) 'Código sem regra foi ignorado'
Assert-Selection ((Get-TestSelection -Paths @('widget/MiniInfos.csproj')).All) 'Projeto não selecionou regressão completa'
Assert-Selection ((Get-TestSelection -All).All) 'Execução completa indisponível'

$failed = $false
try { Get-TestSelection -Domains @('Typo') | Out-Null } catch { $failed = $true }
Assert-Selection $failed 'Nome de domínio inválido foi ignorado'
Write-Host 'Seleção de testes: cenários passaram.'
