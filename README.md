# DynamicWidget

DynamicWidget é um aplicativo desktop para Windows desenvolvido em C# com WinUI 3 e Windows App SDK. Ele apresenta em uma cápsula transparente informações úteis da área de trabalho, incluindo horário, calendário e controles de mídia, com animações, temas e opções de personalização.

O projeto foi criado para explorar interfaces modernas no Windows, composição visual com WinUI 3, animações de janela, integração com APIs de mídia do sistema e persistência local de configurações.

## Visão geral

O widget pode ser exibido em dois formatos:

- **Notch:** fica preso à parte superior da tela.
- **Ilha:** aparece como uma cápsula flutuante, com distância configurável em relação ao topo.

Na forma compacta, o aplicativo pode mostrar o relógio e a capa da mídia em reprodução. Ao passar o mouse sobre o widget, ele se expande para apresentar informações adicionais e controles.

## Funcionalidades

### Relógio e calendário

- Relógio digital ou analógico.
- Horário fixo no fuso `America/Sao_Paulo`.
- Atualização sincronizada com o início de cada minuto.
- Calendário com mês e dias próximos.
- Opção para mostrar ou ocultar o relógio e o calendário.

### Reprodução de mídia

- Integração com a API de controle de mídia do Windows.
- Exibição de título, artista, capa e progresso da reprodução.
- Controles de reprodução, faixa anterior e próxima faixa.
- Atualização orientada a eventos, sem consulta contínua de login ou token externo.
- Funciona com aplicativos que expõem uma sessão de mídia compatível com o Windows, incluindo o Spotify em uso no Windows.

### Personalização

- Quatro temas visuais:
  - Aero Crystal;
  - Purple Crystal;
  - Black Crystal;
  - Meia-noite.
- Opções de opacidade do fundo, cor de destaque e sombra.
- Relógio digital ou analógico.
- Seleção dos elementos exibidos no widget.
- Ajuste dos tempos de expansão e recolhimento.
- Três estilos de movimento: suave, equilibrado e elástico.
- Esmaecimento e ocultação de conteúdo durante a inatividade.
- Configuração para executar o aplicativo junto com o Windows.

### Comportamento da janela

- Janela transparente e sem bordas.
- Modo compacto e modo expandido.
- Opção para ficar sempre sobre as demais janelas ou apenas na área de trabalho.
- Uma única instância do aplicativo por sessão.
- Ao iniciar uma nova instância, o aplicativo existente abre a janela de configurações.
- Salvamento das preferências em `%LocalAppData%\DynamicWidget\settings.json`.

## Tecnologias utilizadas

- C#
- .NET 8
- WinUI 3
- Windows App SDK 1.6
- Windows App SDK APIs de composição e janela
- APIs de mídia do Windows
- WinUIEx
- XAML
- System.Text.Json
- Registro do Windows para inicialização automática

## Requisitos

- Windows 10 versão 2004 ou superior, com build 19041 ou mais recente.
- SDK .NET 8.
- Visual Studio 2022 com suporte ao desenvolvimento desktop para Windows ou uma ferramenta de build compatível.
- Windows App SDK instalado ou restaurado automaticamente pelos pacotes NuGet do projeto.
- Uma aplicação compatível com os controles de mídia do Windows para testar as informações de reprodução.

As arquiteturas configuradas no projeto são `x64` e `ARM64`.

## Como executar

Clone o repositório:

```bash
git clone https://github.com/Viniciusacostaa/DynamicWidget.git
cd DynamicWidget
```

Restaure as dependências e execute o projeto:

```bash
dotnet restore
dotnet run
```

Por padrão, o projeto seleciona a arquitetura `x64`. Para compilar especificamente para `ARM64`, use:

```bash
dotnet build -p:Platform=ARM64
```

Para compilar uma versão de publicação local:

```bash
dotnet publish -c Release -p:Platform=x64
```

Por padrão, o executável publicado será gerado em `bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/`.

## Como usar

1. Execute o aplicativo.
2. Passe o cursor sobre a cápsula para expandir o widget.
3. Clique com o botão direito no widget para abrir as configurações.
4. Ajuste o formato, tema, conteúdo, animações e comportamento.
5. As alterações são aplicadas imediatamente e salvas localmente.

Para iniciar o widget automaticamente com o Windows, habilite a opção correspondente na tela de configurações.

## Estrutura do projeto

```text
DynamicWidget/
|-- Animations/        Animacoes relacionadas ao movimento da capsula
|-- Assets/            Icones e recursos visuais
|-- Helpers/           Metodos auxiliares e interoperabilidade nativa
|-- Models/            Modelos de configuracoes e estado de midia
|-- Services/          Relogio, midia, configuracoes, janela e inicializacao
|-- Themes/            Definicoes dos temas visuais
|-- Views/             Componentes visuais do widget e das configuracoes
|-- App.xaml           Recursos e inicializacao da aplicacao
|-- App.xaml.cs        Ciclo de vida e controle de instancias
|-- MainWindow.xaml    Estrutura visual principal
|-- MainWindow.xaml.cs Comportamento, layout e animacoes da janela
|-- app.manifest       Configuracoes de manifest e DPI
```

## Privacidade e dados

O DynamicWidget não utiliza login externo, token de API ou credenciais para a integração de mídia. Ele lê informações da sessão de mídia exposta pelo Windows.

As configurações são armazenadas somente no computador do usuário, em:

```text
%LocalAppData%\DynamicWidget\settings.json
```

A inicialização automática, quando habilitada, cria uma entrada no registro do usuário atual em:

```text
HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run
```

Essa configuração não exige privilégios administrativos.

## Licença

Nenhuma licença foi definida para este repositório até o momento.

## Autor

Projeto desenvolvido por Vinicius Acosta.
