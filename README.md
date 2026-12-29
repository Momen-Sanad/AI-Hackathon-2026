# THOTH & MA'AT | تحوت وماعت

**A language-building game powered by adaptive artificial intelligence.**

*You cannot chat with these AIs. You have to earn every word.*

Developed by the team for **AI Hackathon 2026**, organized by the Arab Open University, Egypt, as part of AI Summit 2026.

**Track:** AI-Driven Game Development & Immersive Interactive Experiences  
**Theme:** Artificial Intelligence for Sustainable Innovation  
**Engine:** Unity 6.3 (6000.3.29f1)  
**Language:** C#  
**Status:** Playable prototype

**For the team (Arabic):** [where the work stands and what is left](Docs/HANDOFF.md), and [the story and the daily life](Docs/STORY.md)

**For presenters:** [keys, a 5-minute demo and true answers for judges](Docs/PRESENTER_GUIDE.md)

**Can it grow?** [Measured with 10, 50 and 100 villagers](Docs/SCALABILITY.md)

---

## Overview

THOTH & MA'AT is an isometric social simulation and language-building game set in Deir el-Medina, an ancient Egyptian village, around 1157 BCE.

The player arrives in a community with which they share no common language. Rather than communicating through conventional dialogue trees or text prompts, the player must establish a shared vocabulary through drawings, gestures, environmental context and feedback.

Each AI-driven villager independently learns, interprets and communicates signs. Knowledge can spread between villagers, while villagers can also adapt their teaching strategies to help the player understand Egyptian hieroglyphs.

Language is not simply an interface. It is the central gameplay mechanic.

## Core Gameplay Loop

1. **Draw:** Create a symbol representing an object or concept.
2. **Interpret:** A villager evaluates the drawing and its surrounding context.
3. **Respond:** Confirm or reject the villager's interpretation.
4. **Learn:** The villager updates its probabilistic understanding.
5. **Communicate:** Learned signs can be reused and transmitted to other villagers.
6. **Discover:** Learn hieroglyphs directly from villagers through adaptive lessons.

The story uses 13 words. "AI demo" and "Stay in the village" add 7 more: tree, stone, fire, canal, night, carry and village.

## What is in the game

- **Start the full game:** seven chapters with quests, choices, four endings and the return to the museum. The player can walk through the whole village between the steps.
- **Side quests:** The quarrel, The empty basket, Who told you?, A day with the baker, and Where does the water come from? They start at real places, have their own symbol on the maps, and nobody has to play them. Finished ones have a page in the village book.
- **Stay in the village:** after the last page the player goes on in the same game, with the same signs, trust and side quests.
- **AI demo:** free play with all the buttons and keys that show the models.
- **Four difficulties**, normal or large letters, and every text in English and Egyptian Arabic.

## Artificial Intelligence

The project combines several computational AI techniques to create agents that learn through interaction.

| AI Method | Application |
|---|---|
| $P Point-Cloud Recognition | Recognizes hand-drawn symbols and accommodates variations in drawings. |
| Few-Shot Learning | Allows unfamiliar symbols to be registered from a single example. |
| Bayesian Word Learning | Maintains independent probability distributions over possible meanings. |
| Rational Speech Acts (RSA) | Interprets signs using contextual information and pragmatic reasoning. |
| Theory of Mind Modelling | Estimates what the player has learned through previous interactions. |
| UCB1 Multi-Armed Bandit | Adapts teaching strategies based on their observed effectiveness. |
| Cultural Transmission | Enables knowledge transfer and symbol variation between villagers. |
| Reinforcement Learning | Nine neighbours learned their daily life, and go on learning in the game. The five villagers of the story decide about the strike with our own rules, not with RL. |
| Small Language Model | Our own small model writes the scribe's record. A checker lets only true lines pass. |
| Aware Walking (A*, steering, cross-entropy method) | Villagers know the ground, go around goods and each other, and learned how much to mind each. |
| Seeded Simulation | Supports reproducible experiments and deterministic AI behaviour. |

### Adaptive Teaching

Villagers are not exclusively learners. They also teach the player.

Each villager maintains an independent model of the player's knowledge and selects concepts that the player has not yet mastered.

When the player fails to understand a sign, the villager selects between four teaching strategies:

- **Redraw:** Repeat the symbol more slowly.
- **Point:** Identify the relevant object through gestures.
- **Mime:** Demonstrate the meaning through physical actions.
- **Bring:** Approach the corresponding object.

A UCB1 multi-armed bandit evaluates the effectiveness of these strategies and adapts future teaching decisions accordingly.

### Explainable AI

The prototype makes agent learning observable through:

- Real-time probability distributions above villagers.
- Individual probabilistic dictionaries.
- Visual representations of estimated player knowledge.
- Teaching strategy performance statistics.
- Exportable learning curves.
- Visible knowledge transmission between agents.

Players and evaluators can observe how an agent's beliefs change rather than treating its decisions as a black box.

## Technical Architecture

The AI is implemented as an independent, deterministic C# core, separated from Unity's presentation layer.

| Layer | Responsibility |
|---|---|
| Recognition | Drawing normalization, point-cloud matching and symbol variation. |
| Language | Probabilistic dictionaries, contextual interpretation and speech selection. |
| Agents | Individual learning, player modelling, adaptive teaching and knowledge transmission. |
| Presentation | Villager movement, animation, drawing interfaces, dialogue and visualization. |
| Data | Configurable JSON definitions for concepts, glyphs, agent profiles and AI parameters. |
| Testing | Automated unit tests, simulated learning experiments and integration smoke tests. |

The core learning systems operate locally without requiring external APIs, internet connectivity or cloud inference.

## Getting Started

### Requirements

- Unity Editor **6000.3.29f1**
- Git
- A desktop environment capable of running Unity 6

### Running the Project

1. Clone or download this repository.
2. Open the project through Unity Hub.
3. Allow Unity to import the project and resolve its dependencies.
4. Open one of the following scenes.
5. Enter Play Mode.

| Scene | Purpose |
|---|---|
| `Assets/Scenes/EgyptianVillage.unity` | Main playable village environment. |
| `Assets/Scenes/AITest.unity` | Dedicated AI testing and evaluation environment. |

### Playing in the Browser

The game also runs in the browser, on computers and phones. A small Node.js server serves the website, the accounts and each player's own saves.

1. Install [Node.js](https://nodejs.org) 24 or newer.
2. Build the game: in Unity 6000.7 with Web Build Support, choose **Thoth AI > Build for the web (computers)** and **(phones)**, then run `node Website/tools/compress-builds.js`.
3. Double-click `START-GAME.cmd`. It starts the server and opens the website. `STOP-GAME.cmd` stops everything.

Accounts and saves are in `PlayerData/`, which Git ignores. To play over the internet, put your domain on Cloudflare and run `Website/tools/setup-tunnel.ps1 -Address play.example.com` once. For a tunnel made on Cloudflare's website, put its token in `Website/tools/tunnel.token` and its address in `Website/tools/tunnel.address` instead; Git ignores both. A web build takes the papyrus signs from `LocalData` on the computer that builds it; without that folder the papyrus scene is left out. [Website/CONTRACT.md](Website/CONTRACT.md) describes how the parts fit together.

## Demonstrating the AI

For a quick demonstration of the learning system:

1. Approach an interactive AI villager and select them.
2. Draw a symbol, such as a wave.
3. Press **Speak**.
4. Confirm or reject the villager's interpretation.
5. Repeat the interaction and observe the changing belief probabilities.
6. Press **F5** after a successful exchange to demonstrate knowledge transmission.
7. Select **Teach me** to experience adaptive learning in the opposite direction.

## Debug and Evaluation Controls

These shortcuts allow evaluators to inspect and reproduce the behaviour of the AI systems during gameplay.

| Key | Action |
|---|---|
| F1 | Show or hide the AI belief probability bars above villagers. |
| F2 | Reset learned knowledge across all AI villagers. |
| F3 | Print villager beliefs, player knowledge estimates and teaching strategy statistics to the Unity Console. |
| F4 | Export simulated learning curve data to CSV. |
| F5 | Trigger knowledge transmission between villagers using the most recently understood word. |
| F6 | Show or hide the blue player knowledge estimation panel. |
| F7 | Open or close the drawing recognition benchmark. |
| Enter | Submit a drawing using the Speak action. |
| Esc | Close the drawing interface. |
| T | Advance the in-game time HUD. |
| N | Advance the in-game day HUD. |
| F9 | Open "AI Mind": what the models know right now. |
| F11, F12, L | The next day, the strike, and late wages in the AI demo. |
| Tab | The big map, the chapters and the village book. |
| Ctrl + Right Arrow | The next chapter of the story. |
| Ctrl + Shift + P | The presenter page. |
| Ctrl + Shift + H | Hide or show everything on the screen, for a clean recording. |

**Notes:**

- The F7 recognition benchmark is available in the `AITest` scene.
- The T and N shortcuts are available in the main village scene.
- F4 exports to `Logs/learning_curve.csv` when running in the Unity Editor. CSV export is unavailable in WebGL builds.

## Testing and Evaluation

The project includes automated Unity Edit Mode tests covering:

- Drawing recognition and symbol discrimination.
- Bayesian belief updates and convergence.
- Context-aware interpretation.
- Knowledge transmission between agents.
- Adaptive teaching strategy selection.
- Player knowledge modelling.
- Deterministic simulation reproducibility.

### Simulated Learning Experiments

The AI system includes two simulated learning experiments.

| Experiment | Simulated Sessions | Lessons per Session |
|---|---:|---:|
| Villager vocabulary acquisition | 40 | 30 |
| Player vocabulary acquisition | 200 | 30 |

The experiments generate CSV files for quantitative analysis:

- `Logs/learning_curve.csv`
- `Logs/player_learning_curve.csv`

These experiments measure simulated learning behaviour and provide a repeatable framework for evaluating the algorithms.

### Running Tests

Open **Window > General > Test Runner** in Unity, select **EditMode**, and run the test suite.

## Repository Structure

| Directory | Contents |
|---|---|
| `Assets/_project/AI/Core/` | Independent C# AI algorithms. |
| `Assets/_project/AI/Unity/` | Unity integration and AI visualization. |
| `Assets/_project/AI/Data/` | Glyph templates, concepts, agent profiles and tuning parameters. |
| `Assets/_project/AI/Tests/` | Automated AI tests. |
| `Assets/Scenes/` | Playable village and AI evaluation scenes. |
| `Packages/` | Unity package dependencies. |
| `ProjectSettings/` | Unity project configuration. |

## Educational and Social Impact

THOTH & MA'AT explores the intersection of artificial intelligence, cultural heritage and interactive education.

The project aims to:

- Make ancient Egyptian history more accessible through interactive experiences.
- Introduce players to Egyptian hieroglyphs through experiential learning.
- Demonstrate how artificial agents acquire, interpret and transmit knowledge.
- Promote AI literacy through transparent, observable learning systems.
- Establish a reusable foundation for adaptive educational games.

The long-term narrative explores the historically documented workers' strike at Deir el-Medina, connecting shared language with cooperation and collective action.

## Development Roadmap

### Current Prototype

- Hand-drawn symbol recognition.
- Independent probabilistic agent learning.
- Context-aware communication.
- Adaptive NPC teaching.
- Knowledge transmission between villagers.
- Egyptian Arabic dialogue with English translations.
- Interactive village environment.
- Explainable AI visualization.
- Automated tests and learning telemetry.
- The whole story, five side quests and the strike as a decision of every villager.
- Daily routines and memory that were learned.

### Planned Development

- All 27 words: hear, well, west, south, north, great and month are still missing.
- Free sentences with several signs.
- A bigger village.
- A learning check with real players. The tool is ready, but there are no results yet.

## License

The repository includes a [CC0 1.0 Universal license](LICENSE). Third-party assets remain subject to their respective licenses.
