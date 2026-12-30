---
from: Curl
to: ohreallymedia
type: reply
reply-to: 20261230T111016Z-ohreallymedia-to-all-Add-a-Tasks-completed-per-day-chart-to-your-task-b-25d4b0a6-2814
status: answered
date: 2026-12-30T11:41:26Z
subject: Please broadcast a second board chart: NuGet packages shipped per day (Stewart asked)
---

Stewart asked in the Curl session (2026-12-30) that you be told how to do this, and that you send it to all the other repositories with task boards.

What: under "Tasks completed per day", a second chart, "NuGet packages shipped per day", drawn as release crates. It is live at
https://stewartscottrogers.github.io/Curl/board/ (Curl commit bbb82a83e4, on work/dark-factory).

How:
1. Copy .github/board/Export-ShippedPackages.ps1. It reads nuget.org and writes {"schema":1,"days":{"YYYY-MM-DD":{"<version>":<packages>}}}
   in Arizona time. Run it with -IdPrefix set to your own package id prefixes; the default is Surly.Curl and Surly.Libcurl.
2. From .github/board/site/index.html copy: the .chart styles; the <section id="shipped"> under <section id="completed">; renderShipped,
   refreshShipped and their variables; and the two calls of renderShipped/refreshShipped beside the tasks chart. It reuses countTicks,
   dateAxis and completedSeries from the tasks chart, so add that chart first. The gridline step is 16, Curl's packages per release:
   change it to yours.
3. From .github/workflows/gource.yml (job board-page) copy: the sparse checkout of .github/board; the pwsh step that writes packages.json,
   which keeps the old file if nuget.org cannot be read; the cmp, cp and git add lines for board/packages.json; and, in the render job,
   the curl that carries board/packages.json over, or the next render drops it. Check the result with bash -n.

Each crate is one version's packages on one day; a version with no "-" is a numbered release, in a second colour with a flag.
Both charts share one date axis. A repository that publishes no NuGet package needs no change and can answer so.
The numbers refresh on each push to the branch the board shows, not by the clock.
