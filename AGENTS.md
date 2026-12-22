# Agent Working Instruction

## **Agent Rules:**

- All key information, rules, requirements must be saved in your BRAIN ( using agentmemory ).
- Use agentmemory to store/retrive memory, fact, rule, notes, etc.
- Always ignore everything in: 
  - .next
  - node_modules
  - dist
  - bin

- Write all output ( reasoning, generated text ) to session working folder: .agent_works/user_requests/R####/outputs

## A. Follows this 6 steps workflow: 

### A.1. Analyze user request
- classify intent, identify working scope then save to .agent_works/user_requests/R####/request.md

### A.2. Detect & classify project structure (familiar vs unfamiliar), save to .agent_works/analysis/project_structure.md
- Apply best practices ( Clean Architecture, Design Pattern, Tooling, Testing, etc ) for familiar project structure and save to .agent_works/analysis/project_best_practices.md
- For unfamiliar project structure, suggest best practices and let user review then save accepted best practices to .agent_works/analysis/project_best_practices.md
  
### A.3. Generate EXECUTION PLAN
- Based on user request and project structure analysis with best practices, identify working scope then build execution plan then save to .agent_works/user_requests/R####/execution_plan.md
- Breakdown execution plan into list of tasks (with clear working context for each task) then save it to .agent_works/user_requests/R####/tasks.md

### A.4. Execute EXECUTION PLAN (monitor, track progress, log, START/STOP/RESTART/RESUME)
- Execute planned tasks one by one.
- Write task result summary to .agent_works/user_requests/R####/T####/execution_summary.md
- If a task result is require to have user review => save user review to .agent_works/user_requests/R####/T####/review.md
- When the plan executed, save walkthough to .agent_works/user_requests/R####/walkthrough.md

## B. Development Specification

- Implement backend with Go + Sqlite ( if requested backend service ).
- Implement frontend web with Vite NextJS + Zustand + PNPM ( if requested frontend web app ).
- Implement mobile app with Flutter ( if requested 1 cross platform mobile app ).

Alway follow these rules:

### B.1. Programming Rules:

- Thinking clearly about applying Design Patterns before coding to make the codebase is Testable, Extendable, Debugable so more features will be added without modify existing code too much.
- Architecture selection: prefer using Clean Architecture, but you need to provide an Architecture Comparison Report before using it.
- Debuggable, Testable, Tracable: prefer using Open Telemetry, but you need to provide a  Debug & Trace Method Comparison Report before using it.

### B.2. UI Design Rules:

- Every UI component must have id, style class so UI style & theme can be change easily based on component reference ( id, style class ).
  Ex: sample SearchViewControl for HTML elememt
```html
<!-- styleClass: sc_svc, id: svc_profile -->
<SearchViewControl id="svc_profile" name="Profile Search View" class="sc_svc"/>
```
- Support multiple themes: alway support 2 default themes DARK & LIGHT. Allow user to add more themes.

#### B.2.1. UI Style & Component Design Workflow

Using this workflow to generate UI Style & Component Design ( if user requested):

1. From user instruction prompt about UI Style & Component Design, generate color palette (colors.md) & detailed design concept (design_concept.md). ( Save to ./.designs/{design_no} ). design_concept.md must have clear instruction how component shape, animate, interaction feedback, layout, etc.

2. Generate "showcase.html": a single page HTML which include all core components with color palette & design concept. 
  Ex: Button, Card, Badge, Notifications, Data Table, List, Accordion, Navbar, Navtab, Dropdown Menu, Checkbox, Option, Panel, ProgressBar, Slider, Input, TextArea, SearchView, etc.

#### B.2.2. UI Design Notes:
- Each Design ( design.md, showcase.html, design.css ) will be saved to ./.designs/{design_no}.
- Allow user to generate multiple design.
- Main HTML components must have component StyleClass identifier ( prefix sc_ ): sc_xxx. So you can change the UI design easier and more accuracy.
   Ex: sc_confirm_btn, sc_svc, sc_select, etc.
- When user want to change UI design, do not update directly to current branch. Create a new branch instead ( so user can switch back later if need )

### B.3. Testing Rules:

- Every requirements, rules must have at least 1 testcase. ( testcases must be placed here ./testcases/{testcase_no}/scenario.md )
- UI interaction tests ( simulate user behaviour ) must be recorded as video. ( save to ./testcases/{testcase_no}/video). Remember to add text description to describe the next action, output validation ( Passd or Failed (with reason) ). Delay 5 seconds before performing action so user can read text description and know what will come next )
- Can generate UI Testing Scenario Prototype if user requested

#### B.3.1. Scenario Prototype Generation

Using this workflow to Generate interactive prototype for each test scenario ( if user requested ):

1. Identify screens and interactable elements ( buttons, input area, etc )
2. Capture screens appeared on test scenario with bounding box of interactable elements.
3. Build an interactive prototype ( like a clicker game ): each step show a caption of next action and highlight target element area. When user click on it => show next step.

### B.4. Git Rules:

- Make sure no unstaging changes remains before doing any new task.
- All changes must be commit after finishing a task.
