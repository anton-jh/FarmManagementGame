# Implement soil effects: research

First research pass on what real implements do to soil, checked against the parameter table in 04a-soil-implement-effects-spec. It is evidence and proposals only. **Nothing here is decided, and the spec is unchanged.**

| File | Covers |
|---|---|
| README | Main findings, proposals, gaps, questions |
| implements.md | One section per implement type: what it does, evidence, gap to the spec |
| data-tables.md | Published numbers side by side with the spec's: residue burial, roughness, draft, fuel, seeders |
| sources.md | Every source, how much of it was read, and its limits |

## Evidence labels

| Label | Meaning |
|---|---|
| **[A]** | Read in the source document itself |
| **[B]** | Seen only in a search summary or excerpt. Check the source before relying on it |
| **[C]** | Inference or calculation made here |

Source codes such as WEPP7 are listed in sources.md.

## Main findings

### Where the spec holds up

- **Fuel.** Fuel calculated from published draft data is close to the spec for the plough, disc harrows and shallow cultivator (data-tables §3). [C]
- **Deep tine against plough.** At an equal 25 cm on clay, a deep tine needs about 63% of the plough's draft; the spec says 60% of the fuel. [C]
- **Residue burial.** The plough, both disc harrows and the rotavator fall inside or near published values (data-tables §1). [A]
- **Hard clods need moisture and density.** In a lab test on sandy loam, soil tilled dry made clods that were too weak to last. This supports storing `cementation` separately from `aggregateSize`. [A: LYLES]

### Where the evidence disagrees with the spec

1. **Loosening should approach a floor, not subtract a fixed amount.**
   - Spec: a fixed ΔRD per pass. Four ploughings from 0.90 give 0.72, 0.54, 0.36, 0.18 (at full effect, with no recompaction between them). [C]
   - WEPP moves density towards 0.667 × consolidated density, scaled by the share of surface disturbed. Repeat passes add nothing. [A: WEPP7 eq. 7.7.1]
2. **Loosened soil settles again with rain.**
   - WEPP: about half of the maximum rainfall settling has happened after 10 mm, and nearly all after 100 mm. [A: WEPP7 eq. 7.7.9]
   - Spec: slumping affects only over-fine seedbeds in L0 (§6.3).
3. **Tines and power harrows move seeds vertically much less than the spec's mixing suggests.**
   - Chisel plough working at 23 cm: surface seeds ended up mainly at 0–6 cm. The spec's deep tine matrix sends 60% of them below 5 cm. [A: SEEDCH]
   - Power harrow: no significant change to the vertical seed profile. The spec gives it `Mixing` 0.85. [A: SEEDCH, citing Rahman et al. 2000]
   - So breaking clods and moving material between layers need to be independent.
4. **The plough matrix lifts more than the plough can reach.**
   - It moves 70% of L2 (15–35 cm) to L0, but a 25 cm pass reaches only half of L2. For evenly spread material, 50% is the limit. [C]
   - AHDB: ploughing buries 95% of fresh seed and brings up 35% of old seed. [A: AHDB-SEED]
5. **One pass of a power harrow leaves coarser soil than 6 mm.**
   - Measured mean size: 14.6–18.7 mm on ploughed silty clay loam. [A: VARANI]
   - The spec may already agree: if `k` is a simple blend, one pass from 65 mm clods gives about 18 mm. The formula isn't written down. [C]
6. **Rollers may compact less than the spec says.**
   - Three light packers, six passes, lab sandy loam: +0.037 to +0.059 g/cm³, or about +0.02 to +0.03 RD. The spec gives +0.06 to +0.09 per pass. [A: LYLES; RD is C]
   - Weak evidence: the soil had been pre-rolled, and the figure covers the test section rather than only the top 5 cm.
7. **Seeders differ by opener shape, not just disc or tine.**
   - The spec says disc drill smearing is really hair-pinning (§3 ‡). FAO says vertical double discs have the strongest compaction tendency of all no-till openers, a strong smearing tendency *and* hair-pinning. Angled single discs barely smear. [A: FAO]
   - The spec says tine drills do better in wet soil. FAO says hoe openers almost always smear in wet soil, and need skill there. [A: FAO]
8. **Residue type matters.** Fragile residue (oilseed rape, soya, cover crops) is buried up to 30 percentage points more than cereal straw by the same machine. The spec has one value. [A: WEPP9]
9. **Texture changes draft by different amounts.** Sand against clay: plough 0.45, tines 0.65, discs 0.78, harrows and rollers 1.0. The spec has one fuel figure per implement. [A: D497]

## Proposals for the spec

Each needs a decision before 04a changes.

| # | Change | Finding |
|---|---|---|
| P1 | Replace fixed `LooseningDeltaRD` with a target density and a disturbed fraction | 1 |
| P2 | Add settling with cumulative rain after loosening, in every loosened layer | 2 |
| P3 | Replace `LevellingFactor` with a target roughness (mm) and the disturbed fraction; let rain smooth it | data-tables §2 |
| P4 | Set vertical movement separately from fragmentation; cut it for tines and power harrows | 3 |
| P5 | Limit what a pass can lift to the part of the layer it actually reaches | 4 |
| P6 | Split drills by opener: conventional disc, no-till double disc, angled single disc, tine/hoe, winged | 7 |
| P7 | Give each residue a fragile or non-fragile class, with a burial value for each | 8 |
| P8 | Calculate draft from depth, speed and texture (D497 form), and fuel from draft | 9 |
| P9 | Give the power harrow a rotor speed setting: finer tilth against fuel | implements, Power harrow |

P1, P3 and P8 can share one "disturbed fraction" per implement, which also covers strip-till and drills (`WorkedAreaFraction`).

## Gaps

Nothing usable found yet for:

- Pan strength (`Pan`) for any implement
- Fines produced (`Fines`) by implement
- Vertical tillage and passive rotary harrows
- Cambridge, Crosskill and flat rollers compared, by depth
- Mole ploughs, and rhizome fragmentation
- Full 1 cm seed movement matrices. SEEDCH measured them for ten implements, but they are in a supplement that wasn't found
- Workability limits by texture. Only [B] evidence: best tillage moisture is near 0.8–0.9 of the plastic limit

## Questions

1. Which proposals, if any, should become a plan for changing 04a? Suggested first: P1, P4 and P5, because Phase 1 builds on loosening and the transfer matrix.
2. Which region should the machines represent? The spec reads as British or north-west European, but most open data is American.
3. Should the next pass go after the gaps above, or go deeper on seeders?
