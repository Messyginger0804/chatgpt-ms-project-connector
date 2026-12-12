# project-calendar

Source: https://learn.microsoft.com/en-us/office/vba/api/project.calendar

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.calendar

Retrieved (UTC): 2026-12-12T01:15:49.998542+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Calendar object (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.calendar
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 20020eea-e9d5-1930-f11b-3a1e1284594c
---

# Calendar object (Project)

Represents the calendar for a resource or project. The **Calendar** object is a member of the **[Calendars](project.calendars)** collection. **Using the Calendar Object** Use **BaseCalendars** (*index*), where *index* is the calendar index number or calendar name, to return a single **Calendar** object.

**Using the Calendars Collection** Use the **[BaseCalendars](project.project.basecalendars)** property to return a **Calendars** collection. The following example resets the properties of each base calendar in the active project to their default values. Use the **[BaseCalendarCreate](project.application.basecalendarcreate)** method to add a **Calendar** object to the **Calendars** collection. The following example creates a new base calendar.

## Methods

| Name |
| --- |
| [Delete](project.calendar.delete) |
| [Period](project.calendar.period) |
| [Reset](project.calendar.reset) |

## Properties

| Name |
| --- |
| [Application](project.calendar.application) |
| [BaseCalendar](project.calendar.basecalendar) |
| [Enterprise](project.calendar.enterprise) |
| [Exceptions](project.calendar.exceptions) |
| [Guid](project.calendar.guid) |
| [Index](project.calendar.index) |
| [Name](project.calendar.name) |
| [Parent](project.calendar.parent) |
| [ResourceGuid](project.calendar.resourceguid) |
| [WeekDays](project.calendar.weekdays) |
| [WorkWeeks](project.calendar.workweeks) |
| [Years](project.calendar.years) |

### Support and feedback

Have questions or feedback about Office VBA or this documentation? Please see [Office VBA support and feedback](../articles/feedback-support) for guidance about the ways you can receive support and provide feedback.
