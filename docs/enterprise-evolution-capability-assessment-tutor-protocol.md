# Capability Assessment — the Tutor Protocol (Novelox BAP v1.0, transcribed)

Source: pasted spec "Novelox BAP · Capability Assessment — the Tutor protocol v1.0" (10 pages),
companion to [enterprise-evolution-motivation-questionnaire.md](./enterprise-evolution-motivation-questionnaire.md).
Transcribed verbatim for reference before designing the Capability module
(Phases 5 "Capability Building", 6 "Motivation", 7 "Capability Tutor" of the Nine-Layer Change
Framework diagram) and its database model.

## 0. Why this is not a questionnaire

Motivation is self-report against anchors — the person is the only source. Capability is different:

- **Knowledge** can be tested by asking (probe + rubric scoring by the Tutor).
- **Ability** has to be evidenced by what the person has actually done — **never self-rated**. A
  self-rated ability score is explicitly called out as the least reliable number in enterprise
  change (least-skilled people are most confident), so the platform **never collects one**.

This is why the Capability Tutor stays **agentic** (an LLM/agent scoring open answers against a
rubric), even in the "ultra-thin" product version — unlike the Motivation Questionnaire, which is a
fixed-choice form.

## 1. The two halves, scored separately — never averaged

| | What it is | How it is obtained | Failure mode it guards against |
|---|---|---|---|
| **Knowledge** | What the person understands: what the behavior is, when it applies, what separates adequate from good, why it matters. | 4 open probes (§2); Tutor scores the answer against a rubric. | Person can be wrong and not know it — a probe catches this, a self-rating would not. |
| **Ability** | Proficiency in actually performing the behavior in real work. | Evidence of attempts: what was done, when, on what difficulty, with what outcome, who/what can confirm it. | Everyone over-rates this — the evidence ladder (§3.1) is what stops the score drifting. |

- **C for a behavior = min(Knowledge, Ability)**. Never an average.
- **C for a person = the lowest behavior in scope** — the weakest link (same principle as the Role
  Card's "capability is the weakest link" rule already documented for the overall model).
- Neither Knowledge nor Ability is ever shown to the person as a number.

**Why never average**: Knowledge 5 + Ability 2 = can explain it, can't perform it. Knowledge 2 +
Ability 5 = performs a motion without understanding it (breaks on the first case that differs from
what was practiced). An average of 3.5 describes neither and routes both to the same (wrong)
intervention.

## 2. Knowledge — the four probes

Asked once per behavior at baseline, again at each checkpoint. Open questions, answered in the
person's own words; the Tutor scores the answer. The person never sees a scale.

| Probe | Question | What it actually tests |
|---|---|---|
| P1 | "In your own words, what is this?" | Description — does the behavior exist for them as something specific, or only as a phrase from the announcement. |
| P2 | "Walk me through a case this week where this would have applied. Now one where it would not." | Trigger discrimination — the *second* half discriminates; knowing when it does **not** apply separates understanding from recitation. |
| P3 | "What would a poor version of this look like? And a good one?" | Quality discrimination — the probe that separates level 3 from level 4; the one most people fail. |
| P4 | "If somebody skipped it, what would go wrong, and for whom?" | Consequence — whether the behavior is connected to anything, or just a followed step. |

### 2.1 Knowledge rubric (generic instrument; behavior-specific standard comes from the destination/
tomorrow Role Card)

| Level | Description |
|---|---|
| 1 | Cannot describe the behavior. Does not recognize it as expected of them. |
| 2 | Names it in the words of the announcement. Can't say when it applies or what it changes in their own work. |
| 3 | Describes the mechanics correctly. Can't reliably say when it applies, or can't tell adequate from good. |
| **4 (threshold)** | Describes what it is, when it applies, and what separates adequate from good. Gives an example of each. |
| 5 | All of that, plus says why it matters and what breaks downstream when skipped. |

P1/P2 carry levels 1–3; **P3 is what moves someone to 4**; **P4 is what moves someone to 5**.

## 3. Ability — the evidence ladder

Five questions about **attempts**, never about confidence.

| Q | Question | What it establishes |
|---|---|---|
| A1 | "When did you last do this?" | Recency — a skill demonstrated 8 months ago is not current evidence. |
| A2 | "How many times in the last month?" | Frequency — separates level 3 from level 4. |
| A3 | "What kind of case was it — routine, or awkward?" | Difficulty — easy cases ≠ the capability. |
| A4 | "What happened? Did it hold up?" | Outcome — an attempt later reversed is evidence of something, but not ability. |
| A5 | "Is it in the file, or did anyone else see it?" | Corroboration — decides where the answer sits on the ladder below. |

### 3.1 The evidence ladder (not all evidence is worth the same)

| Rung | Evidence | What it can support |
|---|---|---|
| 1 | Attempt logged by the platform itself (Tutor set the step, recorded the result). | Any level. |
| 2 | Artifact exists in the system of record (what the behavior *Produces*, found where it should be). | Any level. |
| 3 | A named person who saw it and can confirm. | Up to 4. |
| 4 | Self-reported instance with specifics (case, roughly when, what happened). | Up to 4, flagged as self-reported. |
| 5 | A claim with no instance behind it. | **Not above 2**, whatever the person says. |

**The rule that does the work: a claim with no instance cannot score above 2.** Not because people
lie, but because "yes, I do that" is a sincere answer to a different question. Asking for the
instance costs one sentence and converts the measure from opinion to record.

### 3.2 Ability rubric

| Level | Description |
|---|---|
| 1 | Has never performed it, nothing adjacent to draw on. |
| 2 | Performed it once, or only in demonstration/training/simulation. |
| 3 | Performs it on real work, irregularly, or only on straightforward cases. Needs help on anything harder. |
| **4 (threshold)** | Performs it on real work, unprompted, on cases of normal difficulty. |
| 5 | Performs it consistently, including hard/unusual cases, and can take someone else through it. |

## 4. The baseline problem (almost nobody has performed the "tomorrow" behavior yet)

A baseline ability assessment that tries to discriminate finely produces noise — a population
reading 1-2 across the board, which is correct but useless for planning. So at baseline the Tutor
asks a second question: **what does this person already do that is adjacent to it?** This is answered
by the **Today Role Card** and the **transition type** (Evolve / Redeploy / Emerge — already in the
Role Card model):

| Transition type | What the Tutor can infer at baseline |
|---|---|
| Evolve | Person performs a version of this today. Ability on the adjacent behavior is relevant evidence, **capped at 3** (see below). |
| Redeploy | Person performs it, but in a different context. Transferable, with the context shift as the risk; also capped at 3. |
| Emerge | Nothing adjacent. Ability starts at 1 — the whole journey is ahead of them. |

**The cap: ability scored on transferred evidence alone cannot exceed 3.** Deliberately below
threshold (4) — someone who's never performed the behavior isn't ready for it however close the
adjacent one looks; a transfer-based 4 would falsely put people in "Ready".

The **basis** (`performed` | `transferred` | `none`) must be recorded alongside the score, so a later
reader can tell a 3-from-evidence apart from a 3-from-inference.

## 5. The check that runs on every micro step

Baseline positions the person; the **micro-step loop** (from Capability Building, §5 of the diagram)
is what moves them — with its own before/after check.

### 5.1 Before the step — 4 gates, in order

| Gate | Question | If it fails |
|---|---|---|
| 1 | Is motivation sufficient? (M ≥4 runs in full; M=3 permits one winnable step; M 1–2 stops capability work.) | Step is not set — person goes to the coach, not to practice. |
| 2 | Is the prerequisite behavior met? (from the Capability Building dependency map) | The prerequisite becomes the step instead — usually why someone is stuck. |
| 3 | Is knowledge sufficient for this step? (knowledge precedes practice) | A knowledge step is set first. |
| 4 | Is the step winnable at this person's current level? | Re-pitched — an unwinnable step teaches the person they can't do the behavior. |

### 5.2 After the step — what the Tutor records

| Field | Rule |
|---|---|
| Attempted | Yes/no. If no, what stopped it — "no time" is an **E2 resources finding**, not a capability one; it routes there. |
| Succeeded | Against the step's own standard, not the behavior's full required level. |
| Difficulty | As set / easier than expected / harder. Persistent "harder than expected" ⇒ the sequence is mis-pitched, not that the person is slow. |
| What was hard | Free text, in the person's words — what the Tutor uses to pitch the next step. |
| Evidence | What the attempt produced and where it can be found — feeds the ability score (§3.1). |

### 5.3 How a step moves a score

- A successful attempt raises ability **by at most one level**.
- **Two consecutive successes at the behavior's required difficulty** sets ability **to** the required
  level — that is the definition of being able to do it.
- A failed attempt **does not lower** a score. It re-pitches the next step. Scores fall only on
  **re-assessment**, never on a single bad instance.
- Knowledge moves only on a **re-probe**, never on a practice outcome (can get a case right without
  understanding why).

## 6. Cross-check against felt capability (I3)

I3 (felt capability) comes from the Motivation Questionnaire. C (actual capability) comes from the
Tutor. **The gap between them is a finding in its own right** — never derived from the capability
score itself.

| Reading | Meaning | Action |
|---|---|---|
| I3 exceeds C by ≥2 | Overconfidence. | Tutor **raises difficulty** rather than reassuring — a harder (but still winnable) case is the only honest correction. |
| C exceeds I3 by ≥2 | Underconfidence. | **Motivation finding, not capability** — routes to the coach. More practice doesn't fix it; a recognized win does. |
| Within 1 | Calibrated. | Nothing — proceed on C. |

## 7. Worked example (B4 — "Challenge an output that conflicts with the file evidence", required level 4)

Illustrates why a blended score is dangerous: on a worked team of 13, **Knowledge 11/13 at or above
required, Ability 3/13**. Under one blended number this reads as "needs another course" — scored
properly it reads correctly: everyone understands it, almost nobody has done it, and only a sequence
of winnable real-case attempts moves it. (Full probe/answer walkthrough in the source doc if needed
for the inter-rater test in §9.3 below.)

## 8. Scoring rules, and what never happens

| Rule | Detail |
|---|---|
| C per behavior | `min(knowledge, ability)`. Never an average or weighted blend. |
| C per person | The lowest behavior **in scope** — named, with a completeness count beside it. |
| Scope | Agile: the release sets due so far. Waterfall: the whole card. |
| Required level | Per behavior, from the destination/tomorrow card. A behavior requiring 5 is not met at 4. |
| Unassessed | **Not a zero.** Reported as `unassessed`; the person is not positioned on the M×C matrix until scope is complete. |
| Decay | Scores fall only on **re-assessment**. A behavior that clears then falls back is flagged `regression`, not "never learned". |
| Never shown | Person never sees a 1–5 scale for knowledge or ability, never asked to self-rate either. |
| Never | A self-rating never sets an ability score on its own. Knowledge and ability are **never collapsed into one stored number** — the database must keep both, because the diagnostic *is* which one is lower. |
| Never | Nothing here reaches performance management (same written commitment as the Motivation instrument). |

## 9. Build notes

### 9.1 Why the Tutor must stay agentic

Every probe in §2 is an open question scored against a rubric — that's judgement, which is why the
Capability Tutor remains an agent even in the thinnest product version. A fully "thin" (non-agentic)
version degrades to a manager-observed checklist: ability can still be evidenced, but **knowledge
cannot be scored at all** — and knowledge is the half that tells you whether to teach or to practice.

### 9.2 Conditional logic

| Condition | Behavior |
|---|---|
| M below 4 | No capability assessment beyond baseline — person stays with the coach. |
| Transition type = Emerge | Skip the adjacency question; ability starts at 1. |
| No instance offered on A5 | Ability capped at 2, cap recorded with its reason. |
| Prerequisite behavior below required | Assessment proceeds, but no micro step is set for this behavior until the prerequisite clears. |
| Re-assessment due | At every checkpoint, and on any release that brings new behaviors into scope. |

### 9.3 Before it is used on anybody

Same inter-rater test as the Motivation instrument: 20 written answers to the 4 knowledge probes,
scored independently by 3 trained people against the §2.1 rubric. Expect disagreement to concentrate
between levels 3 and 4 (the line between describing mechanics and telling adequate from good) — that
line is the threshold and can't be left ambiguous.

### 9.4 Still open (explicitly, in the source doc)

- How long evidence stays current — recommendation: an attempt older than one re-assessment cycle
  supports the score but cannot raise it.
- Whether a corroborating observer must be *named* in the record, or only confirmed to exist.
- Whether the Tutor re-probes all 4 knowledge questions at each checkpoint, or only the one that was
  lowest (cheaper, but risks "teaching to the probe").

## 10. Implications for the EngramsIQ data model

Builds directly on the Role Card model (Today/Tomorrow/Left-behind, transition type) and on the
Motivation model already documented. Proposed entities (illustrative, to refine before implementation):

- `RoleCardBehavior` (shared with Capability Building/Role Card): `behaviorCode`, `requiredLevel`,
  `transitionType` (`Evolve`|`Redeploy`|`Emerge`), looks-like/sounds-like/produces text, benefit link,
  release/milestone grouping. This already needs to exist for Phase 5 regardless of the Tutor.
- `BehaviorKnowledgeAssessment` — one per person × behavior × assessment cycle: 4 probe answers (free
  text), 4 probe-derived indicators, final `knowledgeScore` (1-5), `assessedAt`, `assessorType`
  (`Tutor` agent).
- `BehaviorAbilityAssessment` — one per person × behavior × assessment cycle: A1-A5 answers,
  `evidenceRung` (1-5 per §3.1), `basis` (`performed`|`transferred`|`none`), `abilityScore` (1-5, capped
  per §4/§3.1 rules), `cappedReason` (nullable, e.g. "no instance on A5", "transferred evidence only").
- `BehaviorCapabilityScore` (derived/materialized, never hand-edited): `knowledgeScore`,
  `abilityScore`, `capabilityScore = min(knowledge, ability)`, `status` (`unassessed`|`met`|`not_met`|
  `regression`), scope (which release/milestone this applies to).
- `MicroStepAttempt` — one per person × behavior × step: gates-passed snapshot (§5.1), `attempted`,
  `succeeded`, `difficulty` (`as_set`|`easier`|`harder`), `whatWasHard` (free text), `evidenceRef`
  (pointer to artifact/system-of-record or named corroborator). Two consecutive required-difficulty
  successes trigger the ability-score update rule in §5.3 — this should be a computed trigger, not a
  manually-set field.
- Cross-check view (not a stored table, computed on read): joins `BehaviorAbilityAssessment`/
  `BehaviorCapabilityScore` against the Motivation instrument's I3 score for the same person/behavior
  scope, applying the §6 thresholds (±2) to flag overconfidence/underconfidence routing.
- Same governance constraints as Motivation: knowledge/ability scores never shown to the person as a
  number; never feeds performance management; `unassessed` must be a distinct state, not null-as-zero,
  enforced at the query layer so dashboards can't silently coerce it.

This confirms the dependency chain for Phases 5–7: **Role Card (behaviors + transition type) must
exist first** (Phase 5 prerequisite), then Motivation (Phase 6, independent, gates whether capability
work starts) and Capability Tutor (Phase 7, depends on both Role Card scope and Motivation's M-gate)
can be modeled. Ready to draft the full Phase 5/6/7 plan next.
