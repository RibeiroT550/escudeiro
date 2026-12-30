**English** | [Português](README.pt-BR.md)

# HudMate

An AI assistant over any Windows game, one shortcut away. Press the shortcut, ask, and the answer shows up in a transparent overlay, without leaving the game.

HudMate has no AI of its own. It saves your question and a screenshot in a folder, and the AI you already use, opened in that folder, answers right there.

![RimWorld: the plan of a base for 10 colonists in the overlay and, next to it, the bedroom wing already built in the game](docs/en/rimworld-planta.jpg)

| Space Engineers 2: a 3D totem, built piece by piece | Diablo IV: the build for your level |
|---|---|
| ![A building step of the totem in the overlay and, next to it, the totem already built in space](docs/en/space-engineers-2.jpg) | ![Blizzard Sorcerer build, with what to get at level 5, next to the skill tree](docs/en/diablo-4.jpg) |
| **The Witcher 3: "is there any secret item near where I am?"** | **Space Haven: the plan of a starter ship** |
| ![Answer about the map of The Witcher 3, saying where to find two sword diagrams](docs/en/witcher-3.jpg) | ![Plan of a ship for four crew members, with bedroom, dining room, workshop and central corridor](docs/en/space-haven.jpg) |
| **7 Billion Humans: "I can't get past this screen"** | **Iron Nest: "I just started, what do I do?"** |
| ![Step-by-step with the fixed program in 7 Billion Humans](docs/en/7-billion-humans.jpg) | ![Explanation of the first steps in Iron Nest Heavy Turret Simulator](docs/en/iron-nest.jpg) |

The AI can also comment on your game by itself, if you turn that on. Here it was named Eva:

![Eva's comment on the RimWorld colony: no defense and few people working](docs/en/rimworld-comentario.jpg)

<sub>Real questions and answers, given by AI during development, which may contain mistakes. They were originally in Portuguese and were translated for this page; the games themselves are in Portuguese. The images combine the HudMate overlay with screenshots of the games, not always from the same moment. Games and their trademarks belong to their owners, with no connection to this project.</sub>

Plans follow each game's building rule (walls that take up a block or sit on the line), show the distance to rivers, mountains and roads, and have top, front and side views for 3D games. When you ask where something is, the answer can come with a marked map.

3D builds also have the **Build it** mode: one piece at a time, in the order in which it touches what is already there, with measurements, where it goes and how many blocks to gather.

In games with levels, skills and gear, the **Build** tab shows only what to do at your level and what comes next. Pinned, it becomes a small strip over the game. With the item on screen, ask **Is this item worth it?** and the answer starts with "Swap it" or "Keep yours".

When seeing explains better than reading (where to stand in a fight, a circuit, a production line), the AI makes a **drawing** with boxes, arrows and text, always in HudMate's look.

Before a plan, map, build, table or drawing appears, HudMate measures it and sends back to the AI whatever is wrong: a loose piece, an item going through a wall, text that doesn't fit. It checks measurements and format, not whether the information is right.

With a boss, riddle or secret, the answer comes as a **hint**, and the solution stays behind a button. If a game screen was missing, the AI says which one to open, and a button asks again with the new screenshots.

It also shows steps you check off as you go, task lists, tables and code. The **Copy** button takes the whole code to paste into the game, if it accepts that.

Downloaded a map or guide? The image button, at the bottom of the overlay, opens a JPG or PNG from your PC, with zoom, and it can stay pinned over the game. It works without AI. The AI only gets the image if you check **Send with my next question**.

HudMate was called **Escudeiro** up to version 0.21. If you already used it, you keep the same folder, playthroughs and settings.

## How to use

1. Download `HudMate.exe` from the [releases page](https://github.com/RibeiroT550/hudmate/releases). No installation needed.
2. Open it and confirm the suggested folder.
3. Open your AI in that folder and paste the prompt ("Copy prompt" button). It is a short text that tells the AI to read the full instructions in `PROMPT.md`, in the same folder.
4. In the game, press the shortcut shown in the window. When you close the window, HudMate keeps running, in the icon near the clock.

**Language:** HudMate follows Windows: Portuguese if Windows is in Portuguese, English otherwise. To change it, use the **PT** and **EN** buttons at the top of the settings. The AI gets its instructions and answers in the same language.

**Which model?** A fast one is enough, such as Claude Sonnet: it answers sooner and uses less of your plan. In Claude Code, type `/model sonnet`. To spend as little as possible, try Haiku for the comments; save Opus for 3D plans and hard builds.

**Spending less with Claude Code:** your skills, plugins and connectors enter every conversation and are read again at every comment. The optional **Open Claude in light mode** button, in the settings, opens a terminal already connected, with Sonnet and without them or your personal rules. The folder's permissions still apply.

**New conversation when switching games:** a long conversation costs more, because it is reread with every comment. In light mode, when you switch games after a few answers, or when the conversation gets long, HudMate closes the terminal it opened itself and opens another, minimized. With another AI, it only tells you. What the AI noted about the game stays in the folder. You can turn this off in the settings.

Notifications over the game have adjustable size, time and background transparency, in the **Notifications** tab of the settings.

To show several moments in a single question, press the same shortcut with Shift while playing: it saves the screenshot without opening the overlay, tells you on screen and keeps the last 5. You can change that combination in the settings. The + button next to the screenshot does the same.

With the overlay **pinned**, `Ctrl+Alt+N` checks off the step and shows the next one, without stopping the game. It works for steps, tasks, builds and 3D building. `Ctrl+Shift+→` and `Ctrl+Shift+←` move through the tabs, and the overlay shows where each key leads. You can change the combinations in the settings, even to an F key alone.

For best results, set your game to borderless fullscreen or windowed mode.

| AI | Does it work? |
|---|---|
| Claude Code | Yes |
| Antigravity | Yes |
| Gemini app | No |

Other AIs that can read, write and run commands in a folder should work. Tell us in the issues if you try one.

### Playthroughs

Started the game over? Click the playthrough's name, under the game's name, choose **New playthrough** and name it. Answers, plans, tasks and the memory of the earlier playthrough are kept, and you can pick up where you left off whenever you like. The game's rules and your mods apply to all of them.

### Companion mode

The speech bubble button in the overlay opens the Companion tab. There you can turn on automatic comments for that game: every 2 to 60 minutes of play, the AI sees the moments in which most things changed since the last comment, together in a single image, and gives you an analysis, a tip or a joke. Check the styles you like and they take turns. Comments appear over the game, preferably when the action slows down, and stay in the tab, under the name you give your companion in the settings. There you can also say what you want to be called, and the AI uses it now and then. The tab shows the time left until the next one, and **Comment now** asks for one right away. If the screen is still, as in a loading screen, it waits for it to start changing again.

It is off by default, is set per game, doesn't work in browsers and only takes screenshots with the game in front. The screenshot is deleted after the comment. Each comment uses some of your AI plan.

Optional tip: if you have a strong graphics card, you can try an AI running on your own PC, so you don't use up your plan. It needs to read and write files in the folder and to see images. We haven't tested this yet.

### Where the AI looks things up

The instructions tell the AI to use the sources players use: the game's wiki, guides, Steam discussions and Workshop, Nexus Mods and other mod sites, build sites, PCGamingWiki and patch notes. It says where the answer came from and keeps the best sources for each game. Downloading and installing mods is always up to you.

### Windows showed a warning

The program isn't digitally signed yet, so SmartScreen may warn that the publisher is unknown. Download it **only from this repository's releases page**: copies shared in groups may have been changed. To check the file:

```powershell
Get-FileHash .\HudMate.exe -Algorithm SHA256
```

The result must match the `HudMate.exe.sha256` file of the same version. With the [GitHub CLI](https://cli.github.com), you can also confirm that the file came from this code:

```powershell
gh attestation verify .\HudMate.exe --repo RibeiroT550/hudmate
```

Version 0.24.0 was signed before the repository was renamed: for that one, use `--repo RibeiroT550/escudeiro`.

## Privacy

- HudMate sends nothing to the internet unless you ask: the help buttons open GitHub in your browser, with only the app and Windows versions filled in, and **Check for updates**, in the settings, asks GitHub for the number of the latest version. It sends nothing about you and downloads nothing.
- The support and page buttons open the browser, and only when you click them.
- The name you choose to be called is optional, is sent to your AI with some questions, and can be a nickname.
- Questions, screenshots and answers stay in the folder you chose. **The AI you use receives the screenshots you send**, and its own privacy policy applies.
- The shortcut captures the window in front, and the screenshot is renewed when you return to the overlay or ask another question. Saved ones stay only in memory until you ask. Check the thumbnail before asking and uncheck "Send screenshot" if you don't want to send it.
- An image you open from your PC stays only in memory. If you check it to be sent, a copy goes without the file's hidden data, such as where a photo was taken.
- Companion mode, if you turn it on, looks at that game's screen from time to time (every 5 to 30 seconds) and sends your AI an image with some of those moments. The frames stay only in memory, and the image is deleted after the comment. If another window is in front of the game, it doesn't look and tells you, unless you allow it in the tab: then that window shows up in the image. Avoid it in games with an open chat or personal data on screen.
- **Automatic cleanup:** screenshots older than 30 days go to the Recycle Bin and, if they take more than 500 MB in total, so do the oldest ones. It is on by default, and you can turn it off in "My games". Answers, plans and tasks stay.

## Safety

- **Don't use your AI in the mode that approves everything on its own.** Text in the game chat or on a website may try to give it orders. The prompt tells it to ignore them, but the real protection is your AI asking for permission.
- For Claude Code, HudMate creates `.claude/settings.json` in the folder. It allows only HudMate's two commands (waiting for questions and checking the answer), saving answers and memory, web search and reading some well-known gaming sites (Steam, Fandom, Nexus Mods and others, listed in the file). Everything else still asks for your permission. If you already have that file, or change ours, HudMate leaves it alone.
- Use a folder that exists only on this PC. If it is in the cloud or on a network, anyone who writes to it can change what your AI runs.
- Found a security flaw? See [SECURITY.md](SECURITY.md).

## Online games

HudMate is an ordinary Windows window: it doesn't read the game's memory or inject anything into it. Even so, there is no guarantee that every anti-cheat accepts it, and some games forbid outside help. Check the rules before using it in competitive matches.

## Support

HudMate is free. If you want to contribute, use [Ko-fi](https://ko-fi.com/hudmate). From Brazil, you can also use Pix (random key):

`3a09424f-7d7c-437e-a66a-9ac87b8001da`

Recipient: **Thiago Augusto Ribeiro**. If your bank shows another name, don't pay.

## Uninstall

Uncheck "Start with Windows" in the settings, quit the app from the icon near the clock and delete `HudMate.exe`, the folder you chose and `%APPDATA%\HudMate` (or `%APPDATA%\Escudeiro`, if you used a version up to 0.21).

## For developers

Requires the .NET 10 SDK on Windows. Code and documents are in Portuguese.

- Tests: `dotnet test testes`
- Build the executable: `.\app-gerar.ps1`
- See the interface without opening it on screen: `HudMate.exe --dados <folder with config.json> --amostras <output>`
- Translate: copy `src/Idiomas/en.json`, translate the right-hand side of each line and add the language to `Idioma.Todos`. The AI's instructions are in `src/Pasta/PROMPT.en.md` and `CONVITE.en.md`, chosen in `Ponte.cs`.
- Design and decisions: [docs/desenho.md](docs/desenho.md)

## License

[GPL-3.0](LICENSE). Anyone who distributes a modified version must also open its code. The game names mentioned belong to their owners; this project has no connection with them.
