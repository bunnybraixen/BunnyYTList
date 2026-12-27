import assert from "node:assert/strict";
import { test } from "node:test";
import { addDays, formatDuration, todayInChile } from "./dates.ts";
import { channelQuery, videosQuery, type Filters } from "./filters.ts";

const base: Filters = { period: "all", from: "", to: "", channelId: "", text: "" };
const showAll = { hide: false, minutes: 3 };
const now = new Date("2026-12-28T01:30:00Z"); // still December 27 in Chile

test("today is the day in Chile, not in UTC", () => {
  assert.equal(todayInChile(now), "2026-12-27");
});

test("addDays crosses months and years", () => {
  assert.equal(addDays("2027-01-01", -1), "2026-12-31");
  assert.equal(addDays("2026-09-05", 1), "2026-09-06"); // clocks change in Chile
});

test("durations", () => {
  assert.equal(formatDuration(5), "0:05");
  assert.equal(formatDuration(75), "1:15");
  assert.equal(formatDuration(3723), "1:02:03");
});

test("periods include today", () => {
  assert.equal(videosQuery({ ...base, period: "today" }, showAll, now), "from=2026-12-27");
  assert.equal(videosQuery({ ...base, period: "3days" }, showAll, now), "from=2026-12-25");
  assert.equal(videosQuery({ ...base, period: "week" }, showAll, now), "from=2026-12-21");
  assert.equal(videosQuery(base, showAll, now), "");
});

test("range accepts one end and fixes inverted dates", () => {
  const range = { ...base, period: "range" as const };
  assert.equal(videosQuery({ ...range, from: "2026-12-20" }, showAll), "from=2026-12-20");
  assert.equal(videosQuery({ ...range, to: "2026-12-20" }, showAll), "to=2026-12-20");
  assert.equal(
    videosQuery({ ...range, from: "2026-12-20", to: "2026-12-10" }, showAll),
    "from=2026-12-10&to=2026-12-20",
  );
});

test("dates of a range are ignored in other periods", () => {
  assert.equal(videosQuery({ ...base, from: "2026-12-01", to: "2026-12-02" }, showAll), "");
});

test("text, channel and shorts", () => {
  const query = videosQuery({ ...base, channelId: "UC1", text: " pan & té " }, { hide: true, minutes: 3 });
  assert.equal(query, "minSeconds=181&channelId=UC1&q=pan+%26+t%C3%A9");
  assert.equal(channelQuery("UC1", showAll), "channelId=UC1");
});
