# **Personal Life Management Application**

## **Product Requirements and Domain Architecture Specification**

**Version:** 0.6\
**Date:** 1 December 2026\
**Status:** Working specification\
**Replaces:** Version 0.5\
**Purpose:** Define product requirements, domain concepts, confirmed decisions, proposed directions, and open questions before database design and implementation.

# **1. Purpose and scope**

The application is a self-hosted personal life-management assistant.

It helps users manage:

- Responsibilities and obligations.
- Assets and their maintenance.
- Tasks and larger goals.
- Progress and learning history.
- Historical records of events.
- Time-based reminders.
- Notifications through one or more communication channels.

The application is not intended to be only a task manager.

It combines two important functions:

1. **Reliable responsibility management.** The application must remind users about important responsibilities, such as tax payments, insurance renewals, recurring payments, and vehicle maintenance.
2. **Personal progress management.** The application must help users organize larger goals and preserve a history of learning, actions, and discoveries.

Reliability is a primary product requirement. Missing a dashboard view is inconvenient. Missing an important obligation can have real consequences.

The application must support multiple independent users in one installation. A person may host an installation and allow family members to use it. Each user owns their own domain data.

The application does not assume that users share domain objects merely because they use the same installation.

## **1.1 Product priorities**

1. Reminders must be reliable, including after application downtime.
2. Domain logic must not depend on Telegram or another interface.
3. Historical information must remain trustworthy.
4. Users must have clear ownership of their data.
5. The initial implementation must avoid unnecessary complexity.
6. The domain model must support future extension without introducing speculative features into the first release.

## **1.2 Out of scope for the initial model**

- Microservices and Kubernetes.
- A separate full web frontend.
- A separate Activity entity.
- Milestones and linear percentage-based Quest progress.
- Nested condition groups.
- Condition-based Reminders (condition logic lives in Obligation).
- Automatic creation of Tasks from Obligations.
- Implicit sharing of domain objects between application users.

# **2. Product and deployment architecture**

## **2.1 Confirmed decisions**

| Area                    | Decision                                                               |
| ----------------------- | ---------------------------------------------------------------------- |
| Hosting                 | Self-hosted                                                            |
| Installation model      | Multiple independent users per installation                            |
| User data               | Each user owns their domain objects                                    |
| Initial interface       | Telegram bot                                                           |
| Full web frontend       | Not required for MVP                                                   |
| Browser interface       | A small endpoint or page is acceptable when needed for account linking |
| Domain logic            | Independent of Telegram                                                |
| Notifications           | Provider abstraction required; Telegram first                          |
| Architecture            | Modular monolith                                                       |
| Identity provider       | Authentik                                                              |
| Authentication protocol | OpenID Connect (OIDC)                                                  |
| Authorization           | Owned by the application                                               |
| Registration            | Invitation-only                                                        |
| Background processing   | In-process initially                                                   |
| Scheduler               | Must support recurring jobs, one-time jobs, retries, and recovery      |
| Backup requirement      | Back up all relevant application data                                  |
| Data-loss target        | Zero data loss                                                         |

## **2.2 Multi-user ownership**

Each application user has an independent set of domain objects.

Every domain object belongs to one individual application user. This includes:

- Assets.
- Usage readings.
- Obligations.
- Obligation occurrences.
- Tasks.
- Quests.
- Progress Entries.
- Records.
- Reminders.
- Notifications.
- Attachments.

A multi-user installation does not create shared family objects.

The application must enforce data isolation. A user must not access another user's domain data unless a future sharing feature explicitly allows it.

Sharing and transferring domain objects between users are not part of the current scope.

## **2.3 Authentication and authorization**

Authentik provides authentication and centralized identity through OIDC.

The application owns domain authorization and data ownership.

The application must map an external identity to an internal `ApplicationUser`.

Use the OIDC issuer and subject (`iss` and `sub`) as the external identity key. Do not use email as the permanent identity key.

Domain objects must reference the internal application user. For example, an object may have an `OwnerId`.

Authentication answers:

> Who is this user?

Application authorization answers:

> What data and actions can this user access?

Authentik does not replace application-level authorization.

## **2.4 Invitation policy**

Registration is invitation-only.

Confirmed rules:

- Only an administrator can create invitations.
- An invitation token is single-use.
- An invitation expires after one day.
- An invitation is bound to the intended email address.
- An administrator can revoke an invitation before it is used.
- An invitation token must not be accepted after expiry or revocation.
- The application must validate the authenticated user's email against the invitation's intended email.
- The application consumes the token after successful acceptance.

### **Invitation acceptance**

1. An administrator creates an invitation for an email address.
2. The application generates a single-use invitation token.
3. The invitee authenticates through Authentik.
4. The application validates the token, expiry, revocation state, and email address.
5. The application consumes the invitation.
6. The application associates the authenticated OIDC identity with an internal `ApplicationUser`.

### **Revocation after acceptance**

Revocation applies only to unused invitations.

Once an invitation has been accepted, it is consumed. Revoking an invitation must not disable the user who accepted it.

User access is managed separately through application-user management.

The application must distinguish:

- Invitation management: create, revoke, expire, and consume invitations.
- User management: disable, enable, or remove application users.

## **2.5 Telegram account association**

Each application user must associate a Telegram account before using Telegram-based interactions.

The association process must follow this flow:

1. The user starts a private conversation with the Telegram bot.
2. The application creates a cryptographically random, single-use linking token.
3. The linking token is valid for ten minutes.
4. The bot sends the user a linking URL.
5. The user authenticates through Authentik when required.
6. The user explicitly confirms the Telegram association.
7. The application links the authenticated `ApplicationUser` to the pending Telegram identity.
8. The application consumes the linking token.

Additional rules:

- Use the immutable Telegram user ID, not the Telegram username.
- A Telegram account must not be linked to multiple application users.
- The application must support unlinking a Telegram account later.
- Telegram is responsible for communication.
- Authentik is responsible for authentication.
- The application is responsible for account association and authorization.

Telegram bots cannot initiate a private conversation with a user who has not started the conversation. The linking flow must account for this.

## **2.6 Technology direction**

The following table separates confirmed architectural requirements from technology proposals.

| Area                  | Direction                             | Status                                 |
| --------------------- | ------------------------------------- | -------------------------------------- |
| Application           | ASP.NET Core / .NET                   | Proposed                               |
| Background processing | In-process background processing      | Confirmed                              |
| Database              | PostgreSQL                            | Proposed                               |
| Deployment            | Docker Compose                        | Proposed                               |
| Identity              | Authentik with OIDC                   | Confirmed                              |
| Interface             | Telegram Bot API                      | Confirmed                              |
| Notification provider | Provider abstraction                  | Confirmed                              |
| Scheduler             | Persistent and recoverable scheduling | Requirement confirmed; technology open |
| Data access           | Not selected                          | Open                                   |
| Telegram delivery     | Webhook or long polling               | Open                                   |

The application must use a modular monolith. Do not introduce microservices or Kubernetes without a demonstrated need.

## **2.7 Hosting context**

The planned home server is an ASUS VivoBook with:

- AMD Ryzen 5 5600H.
- 16 GB RAM.
- Approximately 477 GB usable SSD capacity.
- Windows operating system.
- Docker Desktop and WSL2 for self-hosted services.

The exact VivoBook model and SSD expansion options are not known.

# **3. Domain vocabulary**

The following concepts are distinct. Do not combine them only because they can all produce notifications.

| Concept               | Meaning                                                                  | Example                               |
| --------------------- | ------------------------------------------------------------------------ | ------------------------------------- |
| Asset                 | Something the user owns or maintains                                     | Motorcycle, car, house                |
| UsageReading          | A timestamped measurement of asset usage                                 | Motorcycle odometer reading           |
| Obligation            | A continuing responsibility. It can be linked to an Asset and can be calendar-based, usage-based, or both | Renew vehicle insurance; change oil every 6,000 km |
| Obligation Occurrence | One scheduled instance of an Obligation                                  | This year's insurance renewal         |
| Task                  | A discrete action                                                        | Buy engine oil                        |
| Quest                 | A larger goal or project                                                 | Learn C programming                   |
| Progress Entry        | A record of learning or actions within a Quest                           | Notes about a concept learned         |
| Record                | A historical account of an event                                         | Insurance payment                     |
| Reminder              | A trigger configuration that tells the user when to pay attention or act | Every Sunday, check the odometer      |
| Notification          | An individual message generated for delivery                             | Telegram message sent at 9 AM         |
| Audit log             | A technical record of a change inside the application                    | User changed an Obligation's due date |

## **3.1 Important distinctions**

### **Task and Obligation**

A Task represents a discrete action. Once completed, it remains complete.

An Obligation represents a continuing responsibility. Completing one occurrence does not remove the responsibility.

An Obligation does not automatically create Tasks.

A user can fulfil an Obligation and record the fulfilment without creating a Task.

### **Quest and Obligation**

A Quest represents a larger goal or project.

For example, "Learn C programming" is a Quest, not an Obligation or Activity.

### **Reminder and Notification**

A Reminder defines what and when or under what conditions to remind the user.

A Notification is an actual message instance generated for delivery.

A Reminder can generate multiple Notifications.

### **Record and Audit log**

A Record describes something that happened in the user's life.

An Audit log describes a change made inside the application.

### **Progress Entry and Task**

A Progress Entry records learning, actions, discoveries, or reflections within a Quest.

A Progress Entry does not reference a Task.

# **4. Assets and usage readings**

## **4.1 Asset**

An Asset is something a user owns or is responsible for maintaining.

Examples:

- Motorcycle.
- Car.
- House.
- Equipment.

An Asset belongs to exactly one application user.

An Asset cannot be deleted. The user can retire an Asset (soft delete). The state name is **Retired**. Retiring an Asset cannot be undone and stops all of its Obligations (see section 5.6). The application keeps the retired Asset, its UsageReadings, and the Records that reference it.

## **4.2 UsageReading**

A UsageReading is a timestamped observation of an Asset's usage metric.

An Asset has zero or one usage metric. The metric has a name and a unit, for example odometer in km. An Asset such as a TV or land has no usage metric. Support for several metrics per Asset is not part of the initial release.

An Asset that has no usage metric has no UsageReadings. The application does not send usage-reading check-ins for it.

For example, a motorcycle may have an odometer reading.

A UsageReading is not a maintenance event.

Confirmed requirements:

- The application must support weekly usage-reading check-ins for Assets that have a usage metric.
- Users can submit readings through Telegram initially.
- A future dashboard may support manual entry.
- If a user does not respond, the application sends a weekly prompt.
- The application then sends daily follow-ups until the user submits a reading.
- The application tracks missed check-ins and stale usage data.
- The prompt schedule and related behaviour may become configurable later.

Proposed validation, not yet confirmed:

- Reject negative readings.
- Detect readings lower than the previous reading.
- Allow exceptional correction for odometer rollover, replacement, or an earlier mistake.

## **4.3 Asset maintenance**

An Asset maintenance requirement is an Obligation that references an Asset (see section 5.6).

Example (non-binding):

> Change motorcycle oil every six months or every 6,000 km, whichever happens first.

Confirmed conceptual distinctions:

- Asset, UsageReading, and Obligation are separate concepts.
- A UsageReading is an observation.
- A maintenance event is something actually performed.
- Maintenance can be based on time, usage, or both.
- A maintenance completion must capture the completion date and odometer reading.
- The completion data must provide the baseline for subsequent maintenance thresholds.

# **5. Obligations**

## **5.1 Definition**

An Obligation is a continuing responsibility that must be fulfilled.

An Obligation can be:

- One-time or recurring.
- Calendar-based or usage-based.

Examples:

- Pay building or land tax.
- Renew vehicle insurance.
- Pay a recurring bill.
- Service a motorcycle.

An Obligation is not merely a Task with a recurrence setting.

## **5.2 Obligation and Occurrence**

The current conceptual model separates two concepts:

**Obligation**

The continuing responsibility and its recurrence definition.

**Obligation Occurrence**

One scheduled instance of an Obligation. It has its own due date and fulfilment or skip state.

This separation is consistent with the agreed requirements. The final implementation structure remains open.

Confirmed behaviour:

- Support one-time and recurring Obligations.
- Automatically calculate the next occurrence.
- Allow the user to override a calculated occurrence date.
- Preserve completed occurrences.
- Do not overwrite completed occurrences when calculating the next one.
- Late completion must not shift the intended recurrence schedule. This applies to Obligations that use the fixed-schedule anchor mode (see section 5.6).
- The user can skip an individual occurrence.
- A recurring Obligation can be paused.
- Do not automatically generate Tasks from Obligations.
- An Obligation can be fulfilled and recorded without creating a Task.

## **5.3 Recurrence decisions**

The following monthly and yearly recurrence options have been discussed.

**Monthly recurrence**

1. Last day of the next calendar month.
2. Thirty days from the date of creation.

**Yearly recurrence**

1. Last day of the next calendar year.
2. Three hundred and sixty-five days from the date of creation.

The user accepts the 365-day rule, including the one-day difference that can occur around leap years.

Do not assume that every recurrence means the same day number in the next month or year.

The recurrence anchor for later cycles depends on the Obligation's anchor mode (see section 5.6). The anchor for duration-based recurrence in fixed-schedule mode remains open.

## **5.4 Fulfilment and historical details**

When an Obligation occurrence is fulfilled, the application must preserve the fulfilment as a separate Record.

The Obligation manages the continuing responsibility and future schedule.

The Record preserves what actually happened.

For an insurance or payment event, relevant details may include:

- Amount.
- Policy number.
- Insurance provider.
- Policy start date.
- Expiry date.
- Receipt or policy document.
- Actual payment or completion date.

The representation of these event-specific details remains open. The application has not yet selected a generic Record structure or separate type-specific Record structures.

## **5.5 Lifecycle and delivery**

The lifecycle of an Obligation or Occurrence must be separate from notification delivery.

Possible Obligation or Occurrence states include:

- Scheduled.
- Due.
- Overdue.
- Completed.
- Cancelled.
- Rescheduled.
- Paused.
- Skipped.
- Stopped (the Asset is retired).

The exact state machine and the entity that owns each state remain open.

Notification delivery has a separate lifecycle. Possible delivery states include pending, sent, failed, retry scheduled, and cancelled.

## **5.6 Usage-based Obligations and asset maintenance**

Status: Confirmed unless marked Open.

Confirmed:

- An Obligation can optionally reference one Asset.
- An Obligation that is usage-based must reference an Asset that has a usage metric.
- An Asset can have many Obligations, for example an oil change, a service, and an air filter change. An Asset does not hold a reference to an Obligation. The relationship exists through the Obligation's reference to the Asset.
- When the user retires an Asset, the application stops all Obligations that reference that Asset. Each stopped Obligation enters the **Stopped** state with the reason "Asset retired".
- Stopped is its own state. It is not a variant of Cancelled or Paused. A stopped Obligation cannot be resumed.
- A stopped Obligation does not generate new Occurrences or Notifications.
- When an Obligation is stopped, the application discards all of its open Occurrences and all of its pending Notifications. The application keeps them with a cancelled status for history and diagnosis. It does not send discarded Notifications. This is an exception to the send-every-missed-Notification policy in section 11.3.
- When an Asset is retired, the weekly usage-reading prompts and the daily follow-ups for that Asset stop. Reminders associated with that Asset also stop.
- The application discards the pending Notifications of a stopped Reminder in the same way as those of a stopped Obligation. It keeps them with a cancelled status and does not send them.
- The Asset of an existing Obligation cannot be changed. To use a different Asset, the user creates a new Obligation.
- Retiring an Asset cannot be undone. The application does not resume stopped Obligations. To continue a responsibility, the user creates a new Asset and new Obligations.
- Records created earlier for the Asset or its Obligations remain unchanged.
- An Obligation recurrence can be calendar-based, usage-based, or both.
- When an Obligation has both a time condition and a usage condition, the user can choose OR (whichever happens first) or AND (both must be true). Nested groups remain out of scope.
- A usage-based Occurrence can have a usage threshold and an optional due date. It does not need a known due date when it is created.
- When the user enters a UsageReading, the application compares it with the usage threshold of each open usage-based Occurrence for that Asset. If the reading is at or past a threshold, the Occurrence becomes Due and the Obligation generates a "you passed it" Notification. This applies even when the reading passes the threshold by a large margin.
- A usage-based Obligation has an early-warning distance. The user configures it per Obligation. The product owner's example value is 100 km. When a UsageReading is within the early-warning distance of the threshold but has not reached it, the Obligation generates a "coming up" Notification.
- The application generates a "coming up" Notification for every UsageReading within the early-warning distance. It does not limit the number to one per Occurrence.
- "Coming up" is only a Notification. It is not an Occurrence state.
- When an Obligation combines a time condition and a usage condition with AND, the Occurrence becomes Due when the later condition is met.
- With AND, the application generates the "coming up" Notification only when the time condition is already met and the usage condition is the last unmet condition. It does not generate "coming up" while the time condition is unmet.
- With AND, the application generates the "you passed it" Notification only when the Occurrence becomes Due. It does not generate a Notification when only one condition is met.
- When the time condition is the last unmet condition, the scheduler makes the Occurrence Due on that date, and not a UsageReading. The "you passed it" Notification then uses the last known reading, and the Notification must not present that reading as current.
- A Reminder can give advance notice of the date with an offset from the Occurrence due date.
- When an Obligation combines a time condition and a usage condition with OR, the Occurrence becomes Due when the first condition is met. A UsageReading makes it Due when the usage condition is met first. The scheduler makes it Due when the date is reached first.
- With OR, the application generates the "you passed it" Notification when the Occurrence becomes Due. When the scheduler makes it Due, the Notification uses the last known reading and must not present that reading as current.
- With OR, the application generates the "coming up" Notification for every UsageReading within the early-warning distance while the Occurrence is not Due.
- The application evaluates usage thresholds only when a UsageReading is entered. A threshold can be passed between two readings.- Each Obligation has an anchor mode:
  - **Fixed schedule.** The next Occurrence is calculated from the intended schedule. Late completion does not shift it.
  - **From completion.** The next Occurrence is calculated from the actual completion date and reading.
- Asset maintenance uses the from-completion anchor mode. The next threshold is calculated from the reading at completion, not from the previous threshold.
- When an Occurrence is completed, the user supplies the completion date and, for a usage-based Obligation, the usage reading.
- Completing an Occurrence generates the next Occurrence.
- One completion applies to exactly one Obligation. It cannot complete several Obligations.
- The Obligation owns the due-ness of its Occurrences. Reminders do not own this state.
- A Reminder can notify the user at an offset from an Occurrence's due date. A Reminder has no conditions. Condition logic lives only in Obligation (see section 10).
- Creating the Record for a fulfilment and completing the Occurrence are two separate user actions.

Open:

- The order of the two actions, and whether the application links the Record to the Occurrence automatically.
- The exact state machine for usage-based Occurrences.
- Whether a usage metric can be added later to an Asset that has none.
- Whether a usage metric can be changed after the Asset has UsageReadings.

# **6. Tasks**

A Task is a specific action intended to be performed.

Examples:

- Buy engine oil.
- Call the insurance provider.
- Read a chapter.
- Configure backups.

Confirmed decisions:

- A Task can exist independently of a Quest.
- A Task can belong to at most one Quest.
- The Quest relationship is optional.
- Tasks and Progress Entries are separate concepts.
- Progress Entries do not reference Tasks.
- Obligations do not automatically generate Tasks.

Open question:

A Task may or may not be explicitly linked to an Obligation or used as evidence of its fulfilment.

Do not assume that this relationship is required.

# **7. Quests**

A Quest is a larger goal or project the user is pursuing.

Examples:

- Learn C programming.
- Learn systems programming.
- Build a compiler.
- Learn networking.

Confirmed decisions:

- "Learn C programming" is a Quest.
- A Quest is not an Obligation or Activity.
- A Quest may contain Tasks and Progress Entries.
- A Task may exist independently of a Quest.
- A Task belongs to at most one Quest.
- Related Quests can be linked.
- Quests can be paused or abandoned.
- A Quest may have an optional deadline.
- The user wants daily or weekly reminders to work on a Quest.
- No separate Activity, practice Task, or study-session record is needed merely to represent learning.
- Milestones are not part of the initial model.
- There is no linear percentage-based or milestone-based progress tracker.

Open questions:

- Should Quest relationships be parent-child, arbitrary links, or both?
- What are the complete Quest states and transitions?
- Can a completed Quest be reopened?
- Should Quest completion always require an explicit user action?

Do not infer Quest completion from Task completion. Automatic completion has not been confirmed.

# **8. Progress Entries**

A Progress Entry records actual learning, actions, discoveries, or reflections related to a Quest.

Confirmed decisions:

- Every Progress Entry belongs to exactly one Quest.
- A Quest can have many Progress Entries.
- Progress Entries support free-form text.
- A Progress Entry may include images and audio.
- A Progress Entry does not reference a Task.
- Tasks and Progress Entries are independent children of a Quest.
- No session or time tracking is required.
- No milestone system is required.
- No linear progress percentage is required.

A separate conceptual attachment entity, such as `ProgressAttachment`, has been suggested to support multiple attachments.

The exact attachment implementation is not finalized.

# **9. Records and event history**

## **9.1 Purpose**

A Record is a first-class historical account of an event that actually happened.

Examples:

- Insurance payment made.
- Motorcycle serviced.
- Tax paid.
- Course completed.
- Book completed.
- Equipment repaired.

A Record is not a technical application audit log.

| Concept      | What it captures                            |
| ------------ | ------------------------------------------- |
| Record       | An event in the user's life                 |
| Audit log    | A change inside the application             |
| Notification | A message sent to draw the user's attention |

## **9.2 Creation**

A Record can be created in two ways:

1. Completing an Obligation occurrence can create a corresponding Record.
2. A user can create a Record independently, without an associated Obligation.

For example, a user can record an unexpected motorcycle service even if no maintenance Obligation existed before the service.

## **9.3 Event-specific details**

Each Record must support details that are appropriate to its event type.

The application must not force every event into one fixed set of generic fields.

Examples:

| Record type         | Example details                                                               |
| ------------------- | ----------------------------------------------------------------------------- |
| Insurance payment   | Amount, policy number, provider, policy start date, expiry date, payment date |
| Vehicle maintenance | Service date, odometer reading, work performed, cost, service centre          |
| Tax payment         | Amount, tax period, payment date, transaction reference                       |
| Course completion   | Course name, provider, completion date, certificate                           |

The underlying representation is not selected.

Open choices include:

- Type-specific Record structures.
- A generic typed payload.
- Another model that supports event-specific fields.

## **9.4 Optional references**

A Record may optionally reference each of the following:

- At most one Asset.
- At most one Quest.
- At most one Obligation.
- At most one Obligation Occurrence.

All references are optional.

A Record can exist without any of these references.

A Record can reference more than one different entity type at the same time. For example, it can reference both an Asset and a Quest.

These references provide context. They must not make the Record dependent on the continued existence or current state of the referenced entity.

Historical Records must remain available if a related Obligation is cancelled or changed.

## **9.5 Attachments**

A Record supports multiple attachments.

Examples:

- Receipts.
- Invoices.
- Insurance policy documents.
- Certificates.
- Photographs.
- Service reports.

## **9.6 Corrections and immutability**

The application must not silently edit a Record to rewrite history.

A correction creates a new Record.

Confirmed correction rules:

- The original Record remains unchanged.
- The correction is a new Record.
- The correction references the original through `CorrectsRecordId`.
- The correction contains the full corrected event details.
- The correction does not contain only the changed fields.
- Both the original and correction remain in history.

Example:

- Original: motorcycle serviced at 18,500 km, cost ₹3,000.
- Correction: motorcycle serviced at 18,800 km, cost ₹3,000.
- The correction's `CorrectsRecordId` points to the original.

Open questions:

- Should correction attachments be copied from the original or attached independently?
- Can a correction itself be corrected?
- How should the application identify the current or canonical Record in a correction chain?
- Are all Record fields immutable, or can limited metadata such as title or tags be changed?

# **10. Reminders**

## **10.1 First-class domain concept**

Reminder is a first-class domain entity.

It is not merely a field on a Task or Obligation.

Confirmed principles:

- A Reminder can exist independently of any Task, Obligation, Quest, or Asset.
- A Reminder may be associated with a relevant domain entity.
- A Reminder has its own schedule configuration.
- A Reminder can generate multiple Notifications.
- A Reminder does not need to create a Task or Obligation.
- A Reminder has no conditions and no state of its own beyond its schedule. Condition logic lives in Obligation (see section 5.6). This avoids duplicating condition logic and baselines in two entities.

A Reminder represents the instruction and schedule configuration.

A Notification is an individual message instance produced for delivery.

## **10.2 Trigger types**

A Reminder supports two kinds of trigger.

### **Time-based triggers**

The Reminder fires at stated times.

Examples (non-binding):

- Every Sunday at 9 AM, check the motorcycle odometer.
- On the first of every month, pay rent.
- Tomorrow at 10 AM, call someone.

### **Occurrence-relative triggers**

The Reminder fires at an offset from the due date of an Obligation Occurrence.

Example (non-binding): three days before the due date of an insurance renewal Occurrence.

A Reminder cannot use an offset from a usage-based Occurrence that has no due date.

Condition-based Reminders are not part of the initial release. The Obligation evaluates conditions.

## **10.3 Pause and resume**

Manual pause and resume for Reminders are not required in the current scope.

This is separate from application downtime.

The application must recover correctly after outages. This does not imply that users need a pause feature for Reminders.

## **10.4 Reminder associations**

Standalone Reminders are required.

A Reminder may also be associated with a relevant entity, such as an Obligation, Quest, Task, or Asset.

The exact supported association types and cardinality remain open.

It is also open whether a Reminder associated with an Obligation applies to every Occurrence of that Obligation or to one Occurrence only.

# **11. Notifications and delivery**

## **11.1 Notification role**

A Notification is an individual message instance generated by a Reminder or another domain event.

It is sent through a delivery provider, such as Telegram.

Standalone Notifications are supported.

A Notification may also be generated by:

- An Obligation.
- A Quest.
- A Task.
- A Reminder.

Confirmed interaction requirement:

A Notification must support a **"Remind again"** action that schedules another Notification for the following day.

The exact behaviour for standalone and entity-related Notifications remains open.

## **11.2 Delivery provider abstraction**

Confirmed requirements:

- Telegram is the initial delivery provider.
- A provider abstraction is required.
- Email, push, or other providers may be added later.
- A Telegram acceptance response does not prove that the user read the message.
- Exactly-once delivery to an external provider cannot be guaranteed in the general case.
- At-least-once processing with deduplication is the realistic target.

## **11.3 Downtime and recovery**

The application must account for Reminders missed during application downtime.

The selected catch-up policy is:

**Send every missed Notification.**

Do not silently combine missed occurrences into one summary. Do not send only the latest occurrence.

Example:

If a daily Reminder has seven scheduled occurrences while the server is offline, the application must queue and attempt to deliver all seven after recovery.

Required behaviour:

1. Persist Reminder schedules and state in durable storage.
2. Do not rely only on in-memory timers or temporary scheduler jobs.
3. On recovery, identify missed scheduled occurrences.
4. Account for every missed occurrence.
5. Queue every missed Notification for delivery.
6. Preserve each Notification's original scheduled time.
7. Retry failed deliveries when the provider becomes available.
8. Control duplicate processing and duplicate sends as far as possible.
9. Preserve delivery attempts and outcomes for diagnosis.
10. Do not discard missed occurrences because the application was offline.

A prolonged outage may produce many Notifications after recovery.

This is intentional under the current decision.

## **11.4 Application downtime and data downtime**

The application must distinguish two failure modes.

**Application downtime**

The application is not running, but relevant data sources may still be available.

**Data downtime**

The application is not receiving new information, such as odometer readings.

For example, if a motorcycle travels 6,000 km while the application is offline, the application cannot know this until a new reading is submitted.

Obligation conditions must be evaluated when relevant data becomes available again.

The exact recovery behaviour for conditions that become true and later false between observations remains open.

## **11.5 Reliability design directions**

The following are design directions, not final implementation decisions:

- Separate recurrence and condition evaluation from the scheduler.
- Keep recurrence rules in the domain or application model.
- Use the scheduler to wake processing.
- Use durable pending work and delivery-attempt tracking.
- Consider a transactional outbox for reliable Notification creation and dispatch.
- Implement missed-job catch-up, retry, and deduplication.
- Prevent duplicate processing while still honouring the send-all catch-up policy.

# **12. Conceptual relationships**

This section describes domain relationships. It is not a database schema.

It does not prescribe table names, foreign-key layout, or ORM mapping.

- An `ApplicationUser` owns their Assets, Obligations, Quests, Tasks, Records, Reminders, Notifications, and Attachments.
- An Asset has zero or one usage metric, and UsageReadings for that metric.
- An Obligation can optionally reference one Asset. A usage-based Obligation must reference an Asset that has a usage metric. This covers asset maintenance.
- An Asset can have many Obligations.
- An Obligation has one or more Occurrences, subject to finalizing the occurrence model.
- A Task may belong to zero or one Quest.
- A Quest has many Tasks and Progress Entries.
- A Progress Entry belongs to exactly one Quest.
- A Progress Entry may have multiple attachments.
- A Record may optionally reference at most one Asset, one Quest, one Obligation, and one Obligation Occurrence.
- A Record may have multiple attachments.
- A correction Record references the Record it corrects through `CorrectsRecordId`.
- A Reminder has independent meaning.
- A Reminder may optionally relate to another domain entity.
- A Reminder can produce multiple Notifications.
- A Notification can have one or more delivery attempts.
- Notification delivery state is separate from the lifecycle state of the domain object that caused it.

An Obligation owns the due-ness of its Occurrences. A Reminder can notify about an Occurrence, but it is not a subtype of Obligation.

# **13. Open questions**

The following questions are not settled. Do not treat them as implementation requirements until they are resolved.

## **13.1 Assets and maintenance**

1. Partially resolved: the user chooses OR or AND per Obligation. Mixed AND/OR with more than two conditions remains open.
2. What happens when a usage reading is not submitted, is stale, decreases, or is corrected?
3. What is the weekly usage-reading prompt day and time?
4. Can a user submit a reading early?
5. Should the user be able to respond "not used"?
6. What exact behaviour follows missed weekly check-ins and daily follow-ups?

## **13.2 Obligations and occurrences**

1. What is the precise data and lifecycle boundary between Obligation and Occurrence?
2. Partially resolved: each Obligation has an anchor mode (fixed schedule or from completion). What is the anchor for duration-based recurrence in fixed-schedule mode?
3. How do the monthly and yearly recurrence choices apply to intervals such as every three months or every two years?
4. What are the exact pause and resume semantics for recurring Obligations?
5. Does skipping an occurrence affect future recurrence dates?
6. How are recurrence rule changes applied to already-generated future occurrences?
7. What is the exact state machine for Obligation and Occurrence?
8. Can a Task be explicitly linked to an Obligation or used as evidence of fulfilment?
9. What event-specific fields are required for each Obligation category?

## **13.3 Records**

1. How should event-specific details be represented: type-specific structures, a generic typed payload, or another model?
2. Which Record types are needed initially?
3. Should a correction copy the original attachments, or should attachments be added independently?
4. Can a correction itself be corrected, creating a chain?
5. How should the application identify the current or canonical Record in a correction chain?
6. What should happen if a referenced Quest, Obligation, or Occurrence is archived or deleted?
7. Are Records otherwise fully immutable, or can limited metadata fields be edited?

## **13.4 Reminders**

1. Which association types should the initial release support: Obligation, Quest, Task, Asset, Record, or other?
2. What is the association cardinality for Reminder targets?
3. What time-zone rules apply to time-based schedules?
4. How should daylight-saving transitions be handled where relevant?
5. What recurrence capabilities are required for time-based Reminders?
6. How should the "Remind again" interaction relate to a Reminder's schedule?

## **13.5 Notifications and recovery**

1. What is the exact "Remind again" behaviour for standalone and entity-related Notifications?
2. Should the following-day Notification use the same time of day as the original, or a default time?
3. What retry intervals and maximum retry duration should be used for Telegram failures?
4. How should Notification delivery preferences be configured per user?
5. How should Obligation conditions recover when the application was offline and the data source did not capture intermediate values or events?
6. What should happen if a long outage creates a very large number of missed Notifications?
7. How should batching or rate-limiting work without discarding or coalescing Notifications?
8. What retention period is required for delivery attempts and operational logs?
9. How should the application handle an ambiguous provider response, where it is not clear whether a message was delivered?

## **13.6 Quests and relationships**

1. Are Quest relationships parent-child, arbitrary links, or both?
2. Can completed Quests be reopened?
3. What are the exact Quest status transitions?
4. Is Quest completion always an explicit user action?

## **13.7 Identity, deployment, and implementation**

1. Should Telegram use webhooks or long polling?
2. Which persistent scheduler or job-processing approach should be used?
3. What data access strategy should be used?
4. How should files and attachments be stored and backed up?
5. What operational monitoring and health checks are required?
6. What are the detailed user-disable, user-enable, and user-removal policies?
7. Should users be able to change their associated email address, and what verification flow should apply?

# **14. Confirmed decision traceability**

This section records the status of decisions made during the product and architecture discussions.

It does not replace the detailed requirements in earlier sections.

## **14.1 Product and deployment decisions**

| ID  | Decision area                                                                                    | Status                                        |
| --- | ------------------------------------------------------------------------------------------------ | --------------------------------------------- |
| P1  | Multiple independent users per installation                                                      | Confirmed                                     |
| P2  | Every domain object belongs to an individual user                                                | Confirmed                                     |
| P3  | Only an administrator can create invitations                                                     | Confirmed                                     |
| P4  | Invitation token rules: one-day expiry, single use, revocable before use, email binding          | Confirmed                                     |
| P5  | Revocation after invitation acceptance                                                           | Confirmed: Option A                           |
| P6  | Telegram account association is required                                                         | Confirmed                                     |
| P7  | User answered "Yes"; original question wording is not available in the current decision record   | Partially resolved; do not infer the question |
| P8  | Telegram account linking flow                                                                    | Confirmed                                     |
| P9  | Decision remains open; original question wording is not available in the current decision record | Open                                          |
| P10 | Background processing runs in-process                                                            | Confirmed                                     |
| P11 | Scheduler supports recurring jobs, one-time jobs, retries, and downtime recovery                 | Confirmed                                     |
| P12 | Decision remains open; original question wording is not available in the current decision record | Open                                          |
| P13 | Decision remains open; original question wording is not available in the current decision record | Open                                          |
| P14 | Back up all relevant application data; target zero data loss                                     | Confirmed                                     |

The absence of the original wording for P7, P9, P12, and P13 is intentional. Do not reconstruct or guess the missing questions.

## **14.2 Important domain decisions**

| Area                             | Decision                                           | Status    |
| -------------------------------- | -------------------------------------------------- | --------- |
| Activity                         | No separate Activity entity in the initial model   | Confirmed |
| Milestones                       | Removed from initial Quest model                   | Confirmed |
| Quest example                    | "Learn C programming" is a Quest                   | Confirmed |
| Task–Quest relationship          | A Task belongs to at most one Quest                | Confirmed |
| Progress Entry                   | Every Progress Entry belongs to one Quest          | Confirmed |
| Progress Entry–Task relationship | Progress Entries do not reference Tasks            | Confirmed |
| Obligation–Task relationship     | Obligations do not automatically create Tasks      | Confirmed |
| Obligation fulfilment            | Fulfilment is preserved in a separate Record       | Confirmed |
| Record correction                | New correction Record with `CorrectsRecordId`      | Confirmed |
| Reminder                         | First-class domain concept                         | Confirmed |
| Reminder triggers                | Reminders are time-based or Occurrence-relative only; condition logic and thresholds live in Obligation. Reason: avoid duplicated condition logic | Confirmed |
| Missed Notifications             | Send every missed Notification after recovery      | Confirmed |
| Asset maintenance                | Modeled as Obligations that reference an Asset; there is no separate MaintenanceRule | Confirmed |
| Obligation anchor mode           | Each Obligation uses a fixed-schedule or from-completion anchor | Confirmed |
| Obligation due-ness              | The Obligation owns due-ness; Reminders notify about Occurrences | Confirmed |
| Maintenance completion           | Creating the Record and completing the Occurrence are separate actions; one completion applies to exactly one Obligation | Confirmed |
| Obligation–Asset relationship    | The Asset reference is optional; it is required for usage-based Obligations; one Asset can have many Obligations; the Asset of an existing Obligation cannot be changed | Confirmed |
| Usage metric                     | An Asset has zero or one usage metric; usage-based Obligations require an Asset that has one | Confirmed |
| Asset retirement                 | An Asset cannot be deleted; it can only be retired (state "Retired"); retirement cannot be undone | Confirmed |
| Retired Asset side effects       | All its Obligations stop (state "Stopped"); weekly usage prompts and associated Reminders stop | Confirmed |
| Stopped Obligation               | Stopped is its own state and cannot be resumed; open Occurrences and pending Notifications are discarded and kept with a cancelled status | Confirmed |

# **15. Suggested next design sequence**

Resolve domain behaviour before choosing database tables or writing implementation code.

Recommended order:

1. Finalize the Obligation and Occurrence lifecycle, including the open details in section 5.6.
2. Finalize recurrence semantics.
3. Finalize Record event types and correction behaviour.
4. Define Reminder associations, time-based scheduling, and recovery.
5. Define Notification delivery, retry, and catch-up behaviour.
6. Finalize Quest relationships and lifecycle.
7. Derive the database model.
8. Define application modules and implementation boundaries.
9. Select specific infrastructure and implementation technologies where still open.

This sequence is a recommendation. It does not turn the unresolved questions into decisions.

# **16. Specification discipline**

This specification uses four decision statuses.

| Status             | Meaning                                                               |
| ------------------ | --------------------------------------------------------------------- |
| Confirmed          | The user explicitly accepted the decision                             |
| Partially resolved | Some information is available, but the complete decision is not known |
| Proposed           | A possible design or recommendation that has not been accepted        |
| Open               | The decision has not been made                                        |

A decision can also become **superseded** if a later explicit decision replaces it.

Apply these rules when revising the specification:

1. Do not convert an example into a binding requirement.
2. Do not convert a recommendation into a confirmed decision.
3. Do not remove an open question merely because a plausible answer exists.
4. Preserve explicit user decisions even when another design appears more common.
5. Record the reason when a decision is changed or superseded.
6. Do not select database structures before the domain relationships are sufficiently clear.
7. Keep architectural requirements separate from technology choices.
8. Do not claim that a proposed implementation guarantees a reliability property unless the design supports that claim.

# **17. Technical English conversion policy**

The specification is intended for both the user and another person who may implement the software.

Future conversion to Simplified Technical English must follow the following policy.

## **17.1 Standard**

Use **ASD-STE100 Issue 9** as the target standard.

The document must aim to follow its writing rules and approved vocabulary.

Do not claim certified compliance unless the full document has been checked against the complete standard and dictionary.

## **17.2 Audience**

Write for two audiences:

1. The product owner, who must review and approve requirements.
2. The implementer, who must use the specification to design and build the application.

The text must be clear to both audiences.

## **17.3 Technical terminology**

Preserve technical terms when they are necessary for correct meaning.

Examples include:

- OpenID Connect.
- OIDC.
- Telegram Bot API.
- ApplicationUser.
- `OwnerId`.
- `CorrectsRecordId`.
- Transactional outbox.

Do not replace a precise technical term with a simpler but less accurate word.

## **17.4 Glossary**

Maintain a glossary of important domain and technical terms.

The glossary must distinguish domain terms that have specific meanings in this application.

Examples include:

- Asset.
- Obligation.
- Obligation Occurrence.
- Task.
- Quest.
- Progress Entry.
- Record.
- Reminder.
- Notification.
- UsageReading.

Do not use these terms as interchangeable synonyms.

## **17.5 Preserve requirement meaning**

Simplify sentence structure without changing:

- Requirement strength.
- Conditions.
- Exceptions.
- Ownership.
- Cardinality.
- Lifecycle behaviour.
- Data relationships.

Do not weaken a requirement while simplifying its wording.

## **17.6 Examples**

Mark examples as non-binding unless the specification explicitly states that an example is a requirement.

Examples must explain the requirement. They must not introduce additional rules.

## **17.7 Decision status**

Preserve the distinction between:

- Confirmed.
- Partially resolved.
- Proposed.
- Open.
- Superseded.

Do not present an open design question as a confirmed requirement.

## **17.8 Language conventions**

Use American English.

Preserve identifiers, product names, protocol names, and code symbols exactly.

## **17.9 Document organization**

The document may be reorganized to improve clarity and implementation use.

Do not preserve the existing section order only for the sake of continuity.

The final document must remain traceable to the product decisions and requirements.

## **End of specification**

**Version 0.6 status:** Version 0.5 remains unchanged in its own file.

The next useful step is to finalize the Obligation and Occurrence lifecycle, including usage-based Occurrences (section 5.6), before moving to database design.