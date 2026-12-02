# USMT Gui

Interface gráfica (WPF, .NET 10) para o **User State Migration Tool (USMT)** da Microsoft. Feita para técnicos:
roda o **ScanState** no PC antigo e o **LoadState** no PC novo (ou no mesmo PC depois de formatar), tudo a partir
de uma pasta portable, por exemplo num HD externo.

- WPF + MVVM, Clean Architecture, async/await (a UI não trava durante a migração)
- Seleção de usuários (por SID), exclusões da raiz do C:, presets, geração de `config.xml`
- Progresso e log em tempo real, com abertura no CMTrace
- Uma pasta por computador em `STORE\` e em `Logs\`

## Estrutura da pasta portable

```
USMT\
├─ UsmtGui.exe            ← abra este: verificador (.NET Framework 4.8, ~70 KB)
├─ runtime\
│  ├─ UsmtGui.App.exe     ← o aplicativo WPF (.NET 10, framework-dependent, ~1 MB)
│  ├─ UsmtGui.Setup.exe   ← assistente: confere e baixa o que falta (não precisa do .NET 10)
│  ├─ dotnet.exe, host\fxr\…  ← .NET 10 Desktop Runtime (zip de binários, baixado pelo assistente)
│  └─ shared\Microsoft.NETCore.App\…, Microsoft.WindowsDesktop.App\…
├─ shared\
│  ├─ amd64\              ← binários do USMT, do Windows ADK (baixados pelo assistente)
│  ├─ xml\                ← XMLs personalizados (MigApplications, MigAppData, MigUncondExclude, Config)
│  ├─ config\             ← presets.json, state.json, setup.ini (criados no uso)
│  └─ CMTrace.exe         ← opcional
├─ STORE\<computador>\    ← stores do ScanState (criado no uso)
├─ Logs\<computador>\     ← logs (criado no uso)
└─ src\                   ← código-fonte (solution, projetos e testes)
```

Os binários da Microsoft (**runtime do .NET, USMT e CMTrace**) não estão no repositório. Eles são baixados das
fontes oficiais pelo `UsmtGui.Setup.exe`.

## Primeiro uso

1. Baixe o zip da página **[Releases](../../releases)** e extraia numa pasta (ex.: `C:\Offline\USMT` ou no HD externo).
   Ou compile a partir do código (veja abaixo).
2. Execute **`UsmtGui.exe`**. Na primeira vez falta o runtime do .NET, então ele abre o assistente
   (`runtime\UsmtGui.Setup.exe`, pede administrador).
3. Clique em **Baixar tudo que falta**. Quando terminar, clique em **Abrir USMT Gui**.

Depois disso, abra sempre o `UsmtGui.exe`:

- runtime do .NET presente: abre o app (`runtime\UsmtGui.App.exe`) direto;
- runtime faltando: abre o assistente, em vez do aviso padrão do Windows que pede o instalador do .NET;
- USMT faltando em `shared\amd64`: o app avisa e oferece abrir o assistente.

O `UsmtGui.exe` da raiz e o assistente usam o .NET Framework 4.8, que já vem no Windows. Por isso funcionam
mesmo sem o .NET 10. Para abrir o assistente com tudo pronto, use `runtime\UsmtGui.Setup.exe /setup`.

## O que o assistente faz

O `runtime\UsmtGui.Setup.exe` é feito em **.NET Framework 4.8**, que já vem no Windows 10 (1903 ou mais novo) e no
Windows 11. Por isso ele abre mesmo quando o runtime do .NET 10 ainda não foi baixado. Ele trata a pasta acima de `runtime\` como a raiz portable.

| Item | Onde fica | De onde vem | Verificação |
|---|---|---|---|
| .NET 10 Runtime + Desktop Runtime | `runtime\` | Zips de binários x64 da versão 10.0.15 (`builds.dotnet.microsoft.com`) | SHA-512 publicado no `releases.json` da Microsoft |
| USMT | `shared\amd64\` | Windows ADK (`adksetup.exe` em `go.microsoft.com/fwlink/?linkid=2289980`) | Assinatura digital da Microsoft |
| CMTrace (opcional) | `shared\CMTrace.exe` | Cópia do cliente do Configuration Manager (`C:\Windows\CCM`) ou URL interna | Assinatura digital da Microsoft |

### USMT

O USMT não tem download próprio: ele faz parte do **Windows ADK**. O assistente resolve assim:

1. **ADK já instalado no PC:** só copia `User State Migration Tool\amd64` para `shared\amd64`.
2. **Sem ADK:** baixa o `adksetup.exe` oficial e instala **apenas** o recurso *User State Migration Tool*
   (`adksetup.exe /quiet /features OptionId.UserStateMigrationTool`, cerca de 50 MB), copia para `shared\amd64`
   e, com a opção marcada, desinstala o ADK em seguida.
3. **Sem internet ou download bloqueado:** botão **Copiar de uma pasta…**. Aponte para a pasta `amd64` do USMT
   copiada de outro PC (`C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\User State Migration Tool\amd64`).

Download manual do ADK: <https://learn.microsoft.com/windows-hardware/get-started/adk-install>

### .NET Desktop Runtime

O assistente baixa dois **zips de binários** x64 (nunca o instalador) e extrai os dois direto em `runtime\`:

1. **.NET Runtime** (`dotnet-runtime-10.0.15-win-x64.zip`): `dotnet.exe`, `host\fxr` e `shared\Microsoft.NETCore.App`;
2. **Windows Desktop Runtime** (`windowsdesktop-runtime-10.0.15-win-x64.zip`, o arquivo do link
   <https://dotnet.microsoft.com/pt-br/download/dotnet/thank-you/runtime-desktop-10.0.15-windows-x64-binaries-zip>):
   `shared\Microsoft.WindowsDesktop.App`.

O zip do Desktop não traz o .NET base, por isso são dois. O SHA-512 de cada um é conferido com o `releases.json` oficial.
A versão pode ser trocada em `setup.ini` (`DotnetVersion=`). O app (`runtime\UsmtGui.App.exe`) procura o runtime primeiro em `runtime\` e, se não achar,
num .NET 10 instalado no Windows. O `UsmtGui.exe` e o assistente só consideram pronto o runtime da pasta `runtime\`.

Download manual: na página do .NET 10.0, coluna **Binários x64** do *.NET Runtime* e do *.NET Desktop Runtime*. Extraia o conteúdo dos dois zips dentro de `runtime\`.

### CMTrace

A Microsoft não publica o CMTrace avulso. Ele vem com o **Configuration Manager**: no cliente
(`C:\Windows\CCM\CMTrace.exe`) ou na mídia de instalação (`SMSSETUP\TOOLS\CMTrace.exe`). É opcional: o USMT Gui
mostra o log na própria janela.

### Links diferentes

Se algum endereço mudar, copie `shared\config\setup.ini.example` para `shared\config\setup.ini` e ajuste.
Não precisa recompilar.

## Compilar

Requisitos: **.NET SDK 10** (Windows, ou Linux/macOS com `EnableWindowsTargeting`, já ligado no
`Directory.Build.props`).

```powershell
cd src
dotnet test tests\UsmtGui.Tests
.\publish.ps1          # UsmtGui.exe na raiz portable; UsmtGui.App.exe e UsmtGui.Setup.exe em runtime\
```

Projetos em `src`:

| Projeto | Papel |
|---|---|
| `UsmtGui.Domain` | Opções do ScanState/LoadState, perfis, códigos de saída |
| `UsmtGui.Application` | Montagem de comandos, validação, XMLs, leitura de progresso e log |
| `UsmtGui.Infrastructure` | Registro do Windows, processos, sistema de arquivos, JSON |
| `UsmtGui.Wpf` | Interface (MVVM), gera o `runtime\UsmtGui.App.exe` |
| `UsmtGui.Launcher` | Verificador em .NET Framework 4.8, gera o `UsmtGui.exe` da raiz |
| `UsmtGui.Setup` | Assistente em .NET Framework 4.8, gera o `runtime\UsmtGui.Setup.exe` |

## XMLs personalizados (`shared\xml`)

- `MigApplications.xml`: usado no preset *Padrão* no lugar do `MigApp.xml` da Microsoft. Usa `MigSys.dll`,
  por isso o UsmtGui copia o XML e a DLL para `Logs\<PC>\xml` a cada execução.
- `MigAppData.xml`: salva o AppData no store como backup. Usa `NeverRestore()` **de propósito**: o LoadState não
  restaura o AppData por padrão.
- `MigUncondExclude.xml`: exclusões incondicionais. As exclusões da raiz do C: são geradas na hora, pela tela do ScanState.
- `MigDocs.xml` e `MigUser.xml` não podem ser usados juntos (a UI bloqueia).

## Licença

O código deste repositório está sob a licença MIT (veja [LICENSE](LICENSE)).

### Componentes da Microsoft

O USMT, o .NET e o CMTrace são da Microsoft e seguem as licenças deles. Por isso não são redistribuídos aqui:
cada técnico baixa da fonte oficial pelo assistente.
