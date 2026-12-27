---
name: Maritime Obsidian
colors:
  surface: '#021425'
  surface-dim: '#021425'
  surface-bright: '#293b4d'
  surface-container-lowest: '#000f1f'
  surface-container-low: '#0a1d2e'
  surface-container: '#0f2132'
  surface-container-high: '#1a2b3d'
  surface-container-highest: '#253648'
  on-surface: '#d2e4fc'
  on-surface-variant: '#c1c7d0'
  inverse-surface: '#d2e4fc'
  inverse-on-surface: '#203244'
  outline: '#8b919a'
  outline-variant: '#41474f'
  surface-tint: '#96ccff'
  primary: '#96ccff'
  on-primary: '#003353'
  primary-container: '#0b5c8e'
  on-primary-container: '#a6d3ff'
  inverse-primary: '#196395'
  secondary: '#71d6d6'
  on-secondary: '#003737'
  secondary-container: '#329f9f'
  on-secondary-container: '#002f2f'
  tertiary: '#4ed9dc'
  on-tertiary: '#003738'
  tertiary-container: '#006264'
  on-tertiary-container: '#58e1e4'
  error: '#ffb4ab'
  on-error: '#690005'
  error-container: '#93000a'
  on-error-container: '#ffdad6'
  primary-fixed: '#cee5ff'
  primary-fixed-dim: '#96ccff'
  on-primary-fixed: '#001d32'
  on-primary-fixed-variant: '#004a75'
  secondary-fixed: '#8ef3f2'
  secondary-fixed-dim: '#71d6d6'
  on-secondary-fixed: '#002020'
  on-secondary-fixed-variant: '#004f50'
  tertiary-fixed: '#70f6f9'
  tertiary-fixed-dim: '#4ed9dc'
  on-tertiary-fixed: '#002020'
  on-tertiary-fixed-variant: '#004f51'
  background: '#021425'
  on-background: '#d2e4fc'
  surface-variant: '#253648'
typography:
  display-lg:
    fontFamily: Inter
    fontSize: 32px
    fontWeight: '700'
    lineHeight: 40px
    letterSpacing: -0.02em
  display-md:
    fontFamily: Inter
    fontSize: 24px
    fontWeight: '600'
    lineHeight: 32px
    letterSpacing: -0.015em
  headline-lg:
    fontFamily: Inter
    fontSize: 20px
    fontWeight: '600'
    lineHeight: 28px
    letterSpacing: -0.01em
  headline-sm:
    fontFamily: Inter
    fontSize: 16px
    fontWeight: '600'
    lineHeight: 24px
  body-lg:
    fontFamily: Inter
    fontSize: 15px
    fontWeight: '400'
    lineHeight: 22px
  body-md:
    fontFamily: Inter
    fontSize: 13px
    fontWeight: '400'
    lineHeight: 18px
  body-sm:
    fontFamily: Inter
    fontSize: 12px
    fontWeight: '400'
    lineHeight: 16px
  label-md:
    fontFamily: Inter
    fontSize: 12px
    fontWeight: '500'
    lineHeight: 16px
    letterSpacing: 0.01em
  label-sm:
    fontFamily: Inter
    fontSize: 11px
    fontWeight: '500'
    lineHeight: 14px
    letterSpacing: 0.02em
  data-mono:
    fontFamily: JetBrains Mono
    fontSize: 12px
    fontWeight: '500'
    lineHeight: 16px
    letterSpacing: -0.01em
  data-mono-lg:
    fontFamily: JetBrains Mono
    fontSize: 18px
    fontWeight: '600'
    lineHeight: 24px
    letterSpacing: -0.02em
rounded:
  sm: 0.125rem
  DEFAULT: 0.25rem
  md: 0.375rem
  lg: 0.5rem
  xl: 0.75rem
  full: 9999px
spacing:
  gutter: 1rem
  margin: 1.25rem
  space-xs: 0.25rem
  space-sm: 0.5rem
  space-md: 0.75rem
  space-lg: 1.25rem
  space-xl: 2rem
---

## Brand & Style

This design system delivers a high-density, mission-critical desktop management environment engineered for maritime harbormasters, luxury yacht charter dispatchers, and marina operational staff. The interface marries dark-mode navigational precision with high-end nautical luxury.

### Aesthetic Movement & Character
The visual signature combines **Deep Oceanic Glassmorphism** with **Tactical Telemetry**. The UI operates on an atmospheric abyssal backdrop layered with translucent panels, micro-borders, and glowing bioluminescent indicators. Visual noise is eliminated in favor of clean information hierarchy, crisp structural boundaries, and targeted neon state markers.

### Key Visual Pillars
- **Maritime Deep Glass**: Multi-layered surfaces built on deep oceanic navies with subdued backdrop blurs, avoiding flat charcoal monotony.
- **Bioluminescent Telemetry**: High-voltage aqua and sea teal accents denote vital statuses (dock availability, vessel GPS telemetry, charter countdowns) against dark surfaces.
- **Refined Pearl Accents**: Sand and pearl accents elevate the tool beyond utilitarian software, imbuing it with the prestige of a luxury yacht club.
- **Bilingual Symmetry**: Balanced bidirectional layout behavior supporting both Left-to-Right (English) and Right-to-Left (Arabic) scripts without disruption to data density or control logic.

## Colors

The system uses a calibrated maritime palette tuned for low-glare, prolonged desktop operations with high ambient contrast.

### Palette Architecture
- **Primary Navy (`#071A2B`)**: Deep base canvas and container background. Conveys depth, solidity, and high perceived performance.
- **Ocean Blue (`#0B5C8E`)**: Anchors primary navigation, active window headers, and command-level triggers.
- **Sea Teal (`#0E8C8C`)**: Interactive elements, active segmented controls, secondary triggers, and structural hover states.
- **Aqua Glow (`#2EC4C7`)**: Critical telemetry indicators, real-time tracking, live slip statuses, and focus rings.
- **Sand / Pearl (`#E8D9B5`)**: VIP tiers, yacht charter certifications, star ratings, and luxury vessel accents.
- **Off White (`#F5F7FA`)**: Primary typography and high-priority numerical readouts.
- **Slate (`#64748B`)**: Secondary metadata, tabular column dividers, de-emphasized metrics, and form placeholders.

### Functional State Colors
- **Operational / Available**: `#2EC4C7` (Aqua with 15% opacity radial bloom)
- **Reserved / Transit**: `#E8D9B5` (Warm Pearl)
- **Maintenance / Alert**: `#F43F5E` (Crimson)
- **Docked / Inactive**: `#64748B` (Muted Slate)

## Typography

The typographic engine uses **Inter** for Latin scripts paired with **Cairo** for Arabic contexts, while **JetBrains Mono** provides tabular precision for marine coordinates, slip dimensions, vessel call-signs, and financial figures.

### Script Harmonization & RTL Rules
- Arabic glyphs inherit identical optical scale by increasing font-size by 1px where necessary to ensure equal vertical x-height alongside Inter.
- Tabular telemetry (VHF channels, fuel capacities, speed in knots, LAT/LONG) always remains strictly Left-to-Right and renders via `JetBrains Mono` regardless of the current document direction.
- Display and body text dynamically align to the trailing or leading edges based on the `dir="rtl"` or `dir="ltr"` attribute, maintaining equal line-height metrics to prevent panel reflow on language switches.

## Layout & Spacing

Built strictly for desktop application real estate (1280px minimum target width, optimized for 1920x1080 and ultrawide tactical displays), the layout model enforces strict screen space conservation.

### Layout Topology
- **Three-Tier Shell**:
  1. **Primary Navigation Bar**: Fixed 64px vertical rail (collapsible to 220px expanded) anchored to the start edge (left in LTR, right in RTL).
  2. **Contextual Action Ribbon**: 48px persistent sub-header housing search filters, live marina capacity widgets, and quick-charter booking triggers.
  3. **Operational Workspace**: Fluid multi-pane container utilizing splitters for interactive berth maps alongside data matrices.
- **Rhythm**: Standard 4px baseline sub-grid. Internal component padding favors the compact `0.5rem` (`space-sm`) and `0.75rem` (`space-md`) tokens to maximize visible rows in berth booking tables without vertical scrolling.

## Elevation & Depth

Visual hierarchy uses physical glass strata, subtle back-lighting, and thin structural outlines rather than heavy drop shadows.

### Elevation Hierarchy
- **Canvas Base (`#071A2B`)**: Deepest floor. Matte, non-reflective base layer.
- **Container Level 1 (Surface Glass)**: `rgba(11, 30, 48, 0.70)` with `backdrop-filter: blur(16px)` and a continuous 1px outline of `rgba(100, 116, 139, 0.20)` (`border-slate-800/60`).
- **Container Level 2 (Floating Popovers, Flyout Modals)**: `rgba(7, 26, 43, 0.90)` with `backdrop-filter: blur(24px)`, bounded by `rgba(14, 140, 140, 0.40)` and an ambient shadow of `0 12px 32px -4px rgba(0, 0, 0, 0.60)`.
- **Active Interactive Glow**: Elevated cards hosting live vessel events feature a targeted inner rim glow: `box-shadow: inset 0 0 12px 0 rgba(46, 196, 199, 0.12), 0 0 16px -2px rgba(46, 196, 199, 0.25)`.

## Shapes

The design system enforces a precise, disciplined shape language (`roundedness: 1`), conveying modern structural stability suitable for industrial maritime control.

### Corner Radius System
- **Compact Controls (Tags, Inputs, Tooltips)**: 4px (`0.25rem`). Maintains sharp grid lines in dense data views.
- **Standard Surfaces (Cards, Tables, Modals)**: 8px (`0.5rem`). Softens panels without looking overly playful.
- **Focus Indicators**: 2px offset border wrapping precisely around component bounds without clipping text baselines.
- **Map Overlays & Slips**: Pure rectangular vectors (`0px`) with chamfered 2px corner accents on active marina slip bays.

## Components

### Buttons
- **Primary Action (New Charter / Assign Berth)**: Filled background using Ocean Blue (`#0B5C8E`), sharp hover shift to Sea Teal (`#0E8C8C`), white text, 1px border of `rgba(46, 196, 199, 0.40)`, subtle aqua hover glow.
- **Secondary / Tactical**: Translucent navy surface `rgba(11, 92, 142, 0.15)` with a defined Sea Teal border (`#0E8C8C`), text colored in Sand / Pearl (`#E8D9B5`).
- **Ghost Utility**: Transparent background, text colored Slate (`#64748B`), transitions to Off White (`#F5F7FA`) with `rgba(255, 255, 255, 0.05)` fill on hover.

### Inputs & Select Fields
- Dark recessed background (`#040F1A`) bordered by `rgba(100, 116, 139, 0.35)`.
- Height locked to 34px for dense desktop alignment. Text in Off White (`#F5F7FA`), placeholder in Slate (`#64748B`).
- Active focus invokes a 1px border of Aqua (`#2EC4C7`) with a 2px outer glow (`rgba(46, 196, 199, 0.25)`).

### Data Tables (Fleet & Slip Management)
- **Headers**: Sticky, height 36px, typography `label-sm` uppercase, background `rgba(7, 26, 43, 0.95)`, border bottom `1px solid rgba(100, 116, 139, 0.30)`.
- **Rows**: Alternating subtle zebra striping (`rgba(255, 255, 255, 0.015)`), row height 40px, cell padding horizontal `12px`.
- **Hover State**: Entire row transitions to `rgba(14, 140, 140, 0.10)` with an illuminated Aqua (`#2EC4C7`) 2px indicator bar at the leading edge.

### Status Chips & Badges
- **Slip Vacant**: Aqua text (`#2EC4C7`), dark teal translucent background (`rgba(46, 196, 199, 0.10)`), micro border `rgba(46, 196, 199, 0.30)`. Includes a 6px static glowing neon dot.
- **Under Charter / Out at Sea**: Sand/Pearl text (`#E8D9B5`), amber-tinted background (`rgba(232, 217, 181, 0.10)`), border `rgba(232, 217, 181, 0.25)`.
- **Dock Maintenance**: Crimson text (`#F43F5E`), red-tinted background (`rgba(244, 63, 94, 0.10)`).

### Interactive Berth / Marina Grid Cards
- Encased in glass panels (`border-slate-800/60`).
- Displays vessel footprint geometry, owner name, shore-power draw gauge, and quick-action menu.
- Selection triggers an instant neon cyan perimeter trace (`#2EC4C7`) and opens the dock telemetry drawer without layout shift.