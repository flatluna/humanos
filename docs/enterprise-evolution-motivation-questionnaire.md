# Motivation Questionnaire — Specification (Novelox BAP v1.0, transcribed)

Source: pasted spec document "Novelox BAP · Motivation Questionnaire v1.0" (16 pages), transcribed
verbatim for reference before building the UX and the database model for the EngramsIQ Capability /
Motivation module (`HumanOS/EnterpriseEvolution/Capability` per the plug-and-play module convention).

This is the baseline (pre-change) questionnaire. A separate **release questionnaire** exists for
post-deploy measurement and additionally asks E5 and E6 (not asked at baseline — see §1).

## 1. Shape of it

| Screen | What happens |
|---|---|
| 1 — Opening | What this is, who sees what, how long it takes. Then one question: would you like to be able to add comments? |
| 2 — The gate (E1) | Clarity, asked first and alone. At 1, 2 or 3 the questionnaire stops here. |
| 3–6 — Inside you | I1 meaningfulness · I2 willingness · I3 felt capability · I4 belief in success. |
| 7–9 — Around you | E2 resources · E3 supportive norms · E4 safety around mistakes. |
| 10 — Close | What happens next, and a last chance to change the comment decision. |

E5 (help availability) and E6 (practice opportunity) are **not asked at baseline** — they can't be
answered honestly by someone who hasn't yet tried the new way. They appear only in the release
questionnaire.

### 1.1 Why clarity (E1) is asked first and alone

A score from someone who can't say what is changing measures confusion, not motivation. E1 is a
**gate**, not an item:
- **4 or 5** → continue to screen 3.
- **1, 2 or 3** → stop. Record the score, record outcome = `stopped_at_gate`, send the person to their
  manager, record the stop as a number in its own right. This is the only factor where amber (3) also
  blocks — a deliberate asymmetry (every other item treats 3 as amber-but-passable).

## 2. Screen 1 — the opening

Disclosure shown verbatim before the first question (not filed in a policy nobody reads):

> A few questions about this change and how it lands on you.
> Ten to twelve minutes. There are no right answers, and nothing here is a test.
>
> Who sees what:
> - Your manager is told what to work on with you. They are never shown your answers or any score.
> - Your team's results are combined with everyone else's. Nothing that identifies you is shown to
>   anyone, and no group smaller than five is reported at all.
> - None of this ever reaches performance management, promotion or selection. That is committed in
>   writing and signed by the sponsor.
> - Your answers are kept for two years so we can check the questions are working, and are read only
>   by the team that does that.

### 2.1 The comment opt-in question

Asked once, here. Decides whether a comment field appears on every later screen.

> One more thing before we start.
> Would you like to be able to add a comment in your own words as you go?
> If you write one, your manager reads it exactly as you wrote it. If you would rather not, we will
> not ask — the questions on their own are enough.
>
> ○ Yes — I would like the option to comment
> ○ No — just the questions
>
> You can change this at the end.

Why this is safe to ask up front: scoped to comments only; reversible at close; saying no **hides**
the field rather than discarding anything written.

## 3. Screen 2 — the gate: E1 · Clarity

> Which of these is closest to where you are?

| Score | Option (verbatim) |
|---|---|
| 1 | Nobody has told me what this means for my job. |
| 2 | I know what is arriving, but not what it changes about my work. |
| 3 | I know some of it — mostly the mechanics. I am unclear what good looks like. |
| 4 (threshold) | I can say what is expected of me in my own role. |
| 5 | I can say what is expected, and tell adequate apart from good. |

Scored 1–5 top to bottom. The person never sees the numbers or the shading.

- **4 or 5** → continue to screen 3.
- **1, 2 or 3** → stop; record score; `outcome = stopped_at_gate`; notify the manager that this person
  needs the change explained (**without** revealing what they answered); show the stop message:

> Thank you — that is enough for now.
> It sounds like the picture of what this means for your role is not complete yet, and the rest of
> these questions would not be fair to ask until it is.
> Your manager will come back to you on it, and we will pick this up again afterwards.

The instrument never explains the change itself — that would create a second version of the change
narrative and put the questionnaire on the company's side of the conversation (the manager's job).

## 4. Screens 3–9 — the baseline items

Order is fixed: inside the person first, then around them.

### I1 · Meaningfulness — "And what it means for you?"
| Score | Option |
|---|---|
| 1 | I can see why the company is doing it. I cannot see what it has to do with me. |
| 2 | I accept the business case. It does not connect to anything I want. |
| 3 | Parts of it appeal to me. Other parts feel like a loss. |
| 4 (threshold) | I can say, in my own words, what this gives me. |
| 5 | This fits where I want my work to go. |

### I2 · Willingness — "And on actually doing it?"
| Score | Option |
|---|---|
| 1 | I am not willing, or only if things change that I do not expect to change. |
| 2 | I will do it because I have to. |
| 3 | I am willing on some of it. On parts of it I have reservations. |
| 4 (threshold) | Yes. I am willing. |
| 5 | I want to. I have already started trying parts of it. |

### I3 · Felt capability — "Do you think you can do it?"
| Score | Option |
|---|---|
| 1 | I do not think I can do this. |
| 2 | Maybe, with a lot of help. Not on my own. |
| 3 | Confident about some of it, doubtful about the rest — usually the judgement, not the mechanics. |
| 4 (threshold) | I expect to be able to do this with normal effort. |
| 5 | I am confident, and I can point to something I have handled before that tells me so. |

### I4 · Belief in success — "And do you think the change itself will work?"
| Score | Option |
|---|---|
| 1 | I do not think this will work. We have announced things like this before. |
| 2 | I doubt it. I am waiting to be proved wrong. |
| 3 | Some of it will work. Some of it depends on things I doubt will hold. |
| 4 (threshold) | I expect it to succeed. |
| 5 | I am confident it will, and I can say why. |

### E2 · Resources — "Do you have what you need — time, tools, budget?"
| Score | Option |
|---|---|
| 1 | I am being asked to do this on top of everything else, with nothing added. |
| 2 | Something has been provided, but plainly not enough — the training exists, the time to attend it does not. |
| 3 | Adequate in some ways and not others, or adequate except when we are busy — which is when I need it. |
| 4 (threshold) | I have what I need in the main, and I can point to time or tools that were actually allocated. |
| 5 | The resourcing is visibly deliberate. Time was protected for this, and protected against other demands. |

### E3 · Supportive norms — "What is the environment around you like?"
| Score | Option |
|---|---|
| 1 | The environment works against it. The old way is still what gets rewarded. |
| 2 | Nobody obstructs it and nobody backs it. It is tolerated. |
| 3 | It depends on the team or the shift. My surroundings differ from the rest of the organization. |
| 4 (threshold) | Around me, the new way is normal and expected. |
| 5 | People around me actively reinforce it, and that is part of why it feels doable. |

### E4 · Safety around mistakes — "What happens here when somebody gets it wrong while learning?"
| Score | Option |
|---|---|
| 1 | Mistakes carry consequences here. I am careful about visible attempts. |
| 2 | In principle mistakes are fine. I have never seen it tested, and I would not rely on it. |
| 3 | It depends on the mistake, or on who finds out. |
| 4 (threshold) | I have seen a mistake handled as learning — mine or somebody else's. |
| 5 | Trying things is expected here. Error is part of how we work, not a risk to manage. |

## 5. Release-only items (not at baseline)

### E5 · Help availability
| Score | Option |
|---|---|
| 1 | There is nobody. I cannot name anyone whose job it is to help. |
| 2 | There is a channel — a helpdesk, an inbox — but no person, and answers are slow. |
| 3 | Help exists from some sources and not others, or not at the moment I am actually stuck. |
| 4 (threshold) | I can name who helps, and help arrives when I ask. |
| 5 | Help is close and plentiful. Often it is offered before I ask. |

### E6 · Practice opportunity
| Score | Option |
|---|---|
| 1 | I have had no chance to try it. The first real attempt will be live, under pressure. |
| 2 | One demonstration, one session. No repetition. |
| 3 | Chances exist but are irregular, or only on artificial cases. |
| 4 (threshold) | I get regular, realistic chances to try it on work that resembles the real thing. |
| 5 | Practice is frequent, realistic and deliberately ordered from easier to harder. |

## 6. The comment field

Shown under every item, only if `comments_opt_in = true`. Never required.

| Their answer on this item | Prompt shown |
|---|---|
| 1, 2 or 3 | "What would have to change?" |
| 4 or 5 | "Anything you would like to add?" |

Rules:
- Read only by the person's manager, exactly as written. Never scored, summarized into a number, or
  shown beside a score.
- If opted out: field never renders; `comments_opt_in = false`; aggregate unaffected.
- Closing screen offers one more chance to change the decision in **either** direction (opt-in person
  may withhold what they wrote — deleted, not hidden; opt-out person may add one now).

## 7. Screen 10 — the close

> That is everything. Thank you.
> What happens now: your manager will be in touch about what would help you most. They will not see
> your answers.

If opted in:
> You wrote comments on 3 of the 8 questions. Would you still like your manager to read them?
> ○ Yes, share them  ○ No, delete them

If opted out:
> You chose not to add comments. If you would like to add anything now, you can.
> ○ Add a comment  ○ No thank you

### 7.1 What the person sees afterwards

Their own result in full: the description they chose for each item, the band it falls in, and what
that means — **never a number**. A person who never sees their own result has been surveyed rather
than assessed, and answers the next cycle accordingly.

## 8. What the platform computes

| Value | Rule |
|---|---|
| Score | The position of the chosen option, 1 to 5. No weighting, no transformation. |
| Band | Red 1–2 · Amber 3 · Green 4–5. Amber is a barrier requiring an action, never a state to monitor. |
| M | `min(I1, I2)`. Never an average — high willingness cannot lift low meaningfulness. |
| Instruction from M | M 1–2 → motivation work only, capability work does not start. M 3 → one winnable step, then re-read. M 4–5 → both run. |
| Routing | E1–E6 and I4 go to the role accountable for each factor. I1, I2, I3 go to the manager as a **coaching instruction**, never a raw score. |
| Identity flag | Computed, not asked: long tenure in the today role + an identity-carrying behavior in the leave-behind set + I1 at 1 or 2. Changes what the manager is told to listen for, never the score. |
| Gate stops | Counted and reported in their own right, not left as missing rows. |
| **Never computed** | No overall engagement score, no index, no composite single number for a person or a team. |

## 9. Build notes

### 9.1 Conditional logic

| Condition | Behavior |
|---|---|
| `comments_opt_in = true` | Comment field renders under every item, prompt chosen by that item's score. Never required. |
| `comments_opt_in = false` | No field renders anywhere; nothing stored. Close offers one chance to change this. |
| E1 ≤ 3 | Submit gate score; `outcome = stopped_at_gate`; skip all remaining screens; render stop message; raise manager notification. |
| Any item left blank | Blocked at submit. Every item required except the comment. |
| Back navigation | Allowed, except back past the gate once it has been submitted. |
| Resume | A part-finished questionnaire resumes where it stopped for 72 hours, then expires and restarts. |

### 9.2 Presentation rules

- One item per screen (factors are not comparable — never two items on a screen).
- Options always in the same order, 1 at the top (never randomized).
- No numbers, stars, sliders, or color on the options as shown to the person.
- Progress shown as a screen count, never a percentage.
- Wording may be localized/re-skinned per client vocabulary (e.g. "file" → "dossier") but the
  **meaning**, including option 1's severity, must never be softened.

### 9.3 Before it is used on anybody

Run an inter-rater test: 20 written situations, 3 trained people score them independently against the
same options. Where the three disagree, the option wording is ambiguous and must be rewritten — levels
2 and 3 are where disagreement is most likely. Budget ~1 day for this; it is what makes this an
instrument rather than a form.

## 10. Privacy / governance constraints (hard requirements for the data model)

- Manager never sees raw scores or answers — only a derived coaching instruction (from I1/I2/I3) and
  routed items (E1–E6, I4) that go to the role accountable for that factor, not necessarily the manager.
- Aggregated/group reporting only; **no group smaller than 5** may ever be reported.
- Never feeds performance management, promotion, or selection decisions.
- Answers retained for 2 years, readable only by the team that validates the instrument (not general
  HR/manager access).
- Comments are free text to the manager only, verbatim, never scored or summarized.
- No composite/engagement index is ever computed or stored as a single number for a person or team.

## 11. Implications for the EngramsIQ data model

Two questionnaire variants share the same item bank and mechanics, differing only in which items are
asked:
- **Baseline questionnaire**: E1 (gate), I1–I4, E2–E4.
- **Release questionnaire**: same items plus E5, E6.

Proposed entities (illustrative, to be refined before implementation):

- `MotivationQuestionnaireResponse` — one per person × initiative × cycle (baseline or a specific
  release/milestone): `outcome` (`completed` | `stopped_at_gate`), `commentsOptIn`, `startedAt`,
  `completedAt`/`expiresAt` (72h resume window), `cycleType` (`Baseline` | `Release`),
  `relatedMilestoneId` (nullable, for release cycles).
- `MotivationItemResponse` — one row per item per response: `itemCode` (E1, I1–I4, E2–E6), `score`
  (1–5), `band` (derived: Red/Amber/Green), `commentText` (nullable, manager-only).
- Derived/computed (not stored as person-facing numbers, but usable internally for routing):
  `M = min(I1, I2)`, routing instruction, identity flag (computed from tenure + leave-behind behavior +
  I1 ≤ 2 — depends on the Role Card "today/tomorrow/left-behind" model described separately).
- Access control: raw item scores and comments must be restricted to the validation team + the
  specific accountable role per item; manager-facing views expose only the derived coaching
  instruction, never raw scores — this needs to be enforced at the query/authorization layer, not just
  the UI.
- Aggregation views must enforce the n≥5 minimum group size at the query level, not just in the UI.

## 12. Open question for the UX moment

The user's question ("¿en qué momento correcto responde el empleado?") is still open and needs a
decision before building the UX:
- Baseline questionnaire should fire once a milestone/initiative impact is confirmed for that person
  (i.e., once they appear in `ImpactedRoleNames`/role-card assignment for an initiative) and *before*
  capability-building content is pushed to them — per the diagram, M gates whether capability work
  starts at all.
- Release questionnaire should fire after a release/milestone go-live, once the person has had a
  chance to actually try the new way (not immediately at go-live) — timing TBD (e.g. N days after
  milestone `isGoLive` date, or triggered manually by the initiative owner).
