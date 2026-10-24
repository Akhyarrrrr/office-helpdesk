# Office Helpdesk

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

Employees of one fictional small office report IT issues and follow their own tickets. Technicians triage the office queue and work on tickets they claim. Recruiters evaluate the portfolio through shared synthetic demo accounts.

## Product Purpose

Make an office issue understandable and traceable from report to resolution, including a return to investigation when the employee still has a problem.

## Capabilities and Constraints

The approved V1 has login, ticket creation, ownership isolation, queue search/filter/pagination, atomic claims, comments, required resolution notes, reopening with a reason, and activity history. The existing .NET 10, PostgreSQL 17, Angular 22, and Angular Material stack is fixed. Demo credential disclosure is optional and supplied by the backend at runtime; ticket authorization and workflow rules stay enforced by the API. No assets, notifications, attachments, SLA, analytics, or account administration features are added.

## Brand Commitments

English UI. An editorial service register uses horizontal navigation, Instrument Serif headings, Instrument Sans interface text, pale neutral surfaces, blue actions, thin rules, and nearly square controls. Product name remains Office Helpdesk. Ticket counts and history come from actual synthetic demo records.

## Evidence on Hand

Real local browser screenshots and test logs are in ignored .local/. Demo data is synthetic and shared. The current interface and demo access passed local workflow checks. [Remote CI passed](https://github.com/Akhyarrrrr/office-helpdesk/actions/runs/40047905349) for commit 88845bc with 50 API tests, 16 frontend tests, builds, and formatting checks. Public hosting remains undeployed and requires separate approval.

## Accessibility & Inclusion

Keyboard navigation, visible focus, responsive mobile/tablet/desktop layouts, readable contrast, clear validation and recovery, and reduced-motion support are required. Animation must never delay actions or hide required content.
