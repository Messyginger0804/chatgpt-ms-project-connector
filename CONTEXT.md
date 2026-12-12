# Integrated Master Schedule

The schedule describes connected project activities, milestones and their
resources. A cost-loaded schedule also represents labor and materials.

## Language

**Duration**:
Working time over which a task takes place, subject to its calendar.
_Avoid_: Effort, labor hours

**Work**:
Person-effort assigned to a task; ten assigned hours at fifty dollars per hour
represent five hundred dollars of labor, independent of the task's duration.
_Avoid_: Duration

**WBS code**:
A display code expressing a task's place in the work breakdown structure.
_Avoid_: Stable task ID, Project row ID

**Project row ID**:
Microsoft Project's displayed task row number, which may change as rows change.
_Avoid_: WBS code, stable task ID

**Summary task**:
A grouping of child tasks whose dates and costs roll up from those children.
_Avoid_: Independently costed activity

**Milestone**:
A zero-duration event representing a significant project point.
_Avoid_: Ordinary work task
