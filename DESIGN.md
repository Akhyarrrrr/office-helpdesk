---
name: Office Helpdesk — Editorial service register
description: A ruled service register for reporting and resolving office IT issues.
colors:
  primary: '#1947ce'
  primary-deep: '#123aa8'
  primary-wash: '#eaf0fd'
  ink: '#242720'
  muted: '#62685f'
  canvas: '#f7f8f4'
  paper: '#fdfefa'
  line: '#d4d8cf'
  outline: '#7a8275'
  on-primary: '#ffffff'
  open: '#66582c'
  resolved: '#286548'
  error: '#a32622'
typography:
  display:
    fontFamily: 'Instrument Serif, Georgia, serif'
    fontSize: 'clamp(84px, 8vw, 96px)'
    fontWeight: 400
    lineHeight: 0.91
    letterSpacing: '-0.025em'
  headline:
    fontFamily: 'Instrument Serif, Georgia, serif'
    fontSize: '64px'
    fontWeight: 400
    lineHeight: 1.02
    letterSpacing: '-0.025em'
  detail-headline:
    fontFamily: 'Instrument Serif, Georgia, serif'
    fontSize: '52px'
    fontWeight: 400
    lineHeight: 1.05
    letterSpacing: '-0.02em'
  section:
    fontFamily: 'Instrument Serif, Georgia, serif'
    fontSize: '32px'
    fontWeight: 400
  body:
    fontFamily: 'Instrument Sans, Arial, sans-serif'
    fontSize: '16px'
    fontWeight: 400
    lineHeight: 1.6
  label:
    fontFamily: 'Instrument Sans, Arial, sans-serif'
    fontSize: '12px'
    fontWeight: 550
rounded:
  control: '2px'
  skeleton: '1px'
spacing:
  compact: '8px'
  action-gap: '12px'
  field-gap: '20px'
  inset: '24px'
  page-top: '32px'
  desktop-gutter: '52px'
  tablet-gutter: '28px'
  phone-gutter: '22px'
components:
  button-primary:
    backgroundColor: '{colors.primary}'
    textColor: '{colors.on-primary}'
    rounded: '{rounded.control}'
    height: '46px'
  button-primary-hover:
    backgroundColor: '{colors.primary-deep}'
  button-secondary:
    textColor: '{colors.primary}'
    rounded: '{rounded.control}'
    height: '46px'
  outlined-field:
    textColor: '{colors.ink}'
    rounded: '{rounded.control}'
    height: '52px'
  navigation-active:
    textColor: '{colors.primary}'
  ticket-status:
    textColor: '{colors.open}'
  register-row:
    textColor: '{colors.ink}'
    padding: '20px 16px 20px 0'
---

# Design System: Office Helpdesk

## Overview

**Creative North Star: "Editorial service register"**

A horizontal masthead, large serif task headings, and thin rules organize real office support work. Instrument Sans carries controls, metadata, and prose; Instrument Serif gives page and conversation headings a distinct voice. Ticket rows read as a working register, with references, titles, status, and assignment visible together.

**Key Characteristics:**

- Horizontal navigation and a narrow role/demo context strip.
- Self-hosted Instrument Serif headings and Instrument Sans interface text.
- Pale neutral surfaces, blue actions, and thin rules.
- Flat ticket registers and text-labeled workflow states.
- Real activity history beside the main detail content on wide screens.

## Colors

### Primary

Primary blue marks actions, active navigation, ticket references, focus, and the login wordmark accent. Its deeper variant handles links and primary-button hover; the wash supplies a pale accent surface. White is the text color on filled primary actions.

### Neutral

Canvas is the page ground; paper is the masthead and Material surface. Ink carries primary text and major rules. Muted carries supporting text and metadata; line separates ledger entries and sections. Outline is the Material field boundary. Use the frontmatter values as the palette source rather than introducing an alternative neutral scale.

Open uses an ochre text color and hollow square, In Progress uses blue and a filled square, and Resolved uses green and a filled circle. The visible status label remains essential. Error text uses the established red. Priority uses a labeled vertical mark with height and color changes.

## Typography

Both fonts are served from `frontend/public/fonts` with `font-display: swap` and their OFL licenses. Instrument Sans declares weights 400–700; Instrument Serif uses 400.

- Display is the login introduction: fluid on wide screens, then 88px below 950px and 64px below 700px. The sign-in task heading is separate: 60px, 52px below 950px, and 48px below 700px.
- Task headlines use the headline role, reducing to 58px below 850px and 52px below 550px. Account uses the same desktop/tablet scale, with its phone step at 600px.
- Detail titles use the detail-headline role, reducing to 46px below 1000px and 37px below 700px. Long titles wrap; they are not truncated.
- Conversation section headings use the section role; phone comments use 30px. The wide-screen activity heading is a compact 13px sans heading and becomes a 30px serif heading on phones.
- Desktop register titles use 18px/500 sans; narrow list titles use 22px, reducing to 20px below 700px. References and timestamps use tabular numerals where implemented.
- Description prose is 16px with a 1.9 line height and a 70ch maximum; it becomes 15px below 550px. Metadata is typically 10–14px. Do not reduce essential controls to the metadata scale.

## Layout

The desktop masthead is 76px tall with 52px side gutters. A context strip uses 8px vertical padding beneath it; authenticated main content starts with 32px top padding. The ticket shell has a 1336px maximum width. At 1000px the shell uses 28px gutters. At 650px it uses 22px gutters, and navigation moves into a second horizontal header row. From 1600px, the outer gutters grow to center the working area around a 1440px span.

The list uses a five-column ruled table from 1080px. Below that, the same real records become flat ledger entries: two columns from 700px and one column below it. Despite the retained template class name, these entries have no card background, outline, shadow, or rounded container. Mobile filters use a disclosure; values survive hiding and resizing. Result counts come from the API and keep their workspace/filter context.

Creation places the form beside a 260px writing guide, narrows the guide at 900px, and stacks it after the form at 650px. Detail places description, resolution, next action, and comments in the main column, with facts and the actual activity history in a 280px side column. The side column narrows to 240px below 1000px. At 700px, the visual sequence is description/resolution, next action, facts, comments, then activity history. The main detail content precedes the aside in the DOM.

Login keeps its form first in the DOM. Desktop grid placement puts the introduction left and the form right; below 700px the form is visually first and the introduction follows. Account identity and session facts use a ruled two-column layout, stacking below 600px. No sidebar is part of the current shell.

## Elevation & Depth

Authored layout surfaces have no shadows. Hierarchy comes from typography, space, strong section rules, and lighter entry dividers. The next-action area has a pale blue background and thin boundary; it does not float. Material overlays retain their framework behavior. Do not turn each section or ticket entry into an elevated card.

## Shapes

Controls and select panels use nearly square corners (2px); ledger sections have square boundaries. The masthead symbol consists of three slanted blue bars. Small square and circle state markers carry meaning with their adjacent labels. Authored line icons remain available for actions and supporting notices; they do not substitute for text labels.

## Components

### Buttons and fields

Material buttons keep their semantics and states with a 46px minimum height. The sign-in submit button is 50px. Filled actions use primary blue; hover deepens the color and moves the button upward by 1px, and active returns it to rest. Outlined and text actions remain secondary. Fields retain Material validation, hints, selects, and overlays with a 52px container and 14px input text. A 2px blue focus outline sits 4px outside focusable elements.

### Demo access

The optional demo disclosure shows a runtime password supplied by the server. Account buttons fill both sign-in fields without submitting. Keep the shared-data notice, long-password wrapping, and retry separate from manual sign-in. Never embed credentials in source or screenshots committed to the repository.

### Navigation

Horizontal text links use muted text at rest, ink on hover, and blue when active. A 2px blue underline reveals from the left for hover or current location. Navigation labels remain role-aware; the current ticket section includes detail routes. Account initials sit in a small square outlined avatar.

### Ticket register and status

Desktop entries have 20px vertical cell padding, a 70px reference column within the title cell, and a rule between records. Hover adds a subtle neutral tint. Status has no pill background: text and a small state marker sit directly on the surface. Narrow entries preserve assignment, category, priority, date, and reporter where the role requires it.

### Workflow, comments, and history

The next-action block gives the current permitted action a bounded blue-tinted area. Action forms retain required notes, explicit confirmation/cancel controls, and draft/conflict recovery. Comments use square initial avatars and ruled entries. History is the actual API activity list, with actor, action, timestamp, and available notes along a thin vertical line; it is not an illustrative ticket journey.

### Loading, recovery, and motion

Empty/error/loading states keep their real actions and accessible status or alert text. Pending skeletons may sweep continuously while loading. Page arrival is bounded at 520ms; desktop register rows arrive in 500ms with 35ms offsets on the first six rows, capped at 175ms. The login accent rule draws once in 700ms. State/editor reveals use 220ms; buttons use 180ms feedback; navigation underline uses 240ms. The shared arrival easing is `cubic-bezier(0.16, 1, 0.3, 1)`. No runtime motion library was added.

Reduced-motion CSS reduces animations and transitions to 0.01ms, limits animation iterations to one, and removes smooth scrolling. The skip link and route focus target support keyboard access. Content and actions must remain available without waiting for an animation. These implementation details do not constitute an accessibility certification.

## Do's and Don'ts

### Do:

- Do use serif type for page and conversation hierarchy, and sans type for controls, prose, and data.
- Do use rules and spacing to separate real records and sections.
- Do preserve task order, labels, validation, draft recovery, URL filters, and role permissions.
- Do keep synthetic-data disclosure visible and activity history factual.
- Do check phone, intermediate, and desktop layouts with realistic text lengths.

### Don't:

- Keep navigation horizontal and record surfaces flat.
- Don't add fabricated metrics, organizations, testimonials, or activity records.
- Don't hide essential information or delay input for motion.
- Keep screenshots and verification evidence current.
