import assert from 'node:assert/strict'
import test from 'node:test'
import { calendarDaysBetween, toCalendarDate } from './calendarDate.js'

test('toCalendarDate preserves a selected local date when UTC falls on the previous day', () => {
  const previousTimezone = process.env.TZ
  process.env.TZ = 'Pacific/Kiritimati'

  try {
    const selectedDate = new Date(2026, 11, 1, 0, 30)

    assert.equal(selectedDate.toISOString().slice(0, 10), '2026-11-30')
    assert.equal(toCalendarDate(selectedDate), '2026-12-01')
  } finally {
    if (previousTimezone === undefined) delete process.env.TZ
    else process.env.TZ = previousTimezone
  }
})

test('toCalendarDate preserves the selected day across a daylight-saving transition', () => {
  const previousTimezone = process.env.TZ
  process.env.TZ = 'America/Los_Angeles'

  try {
    const beforeTransition = new Date(2026, 2, 8, 1, 30)
    const afterTransition = new Date(2026, 2, 8, 3, 30)

    assert.equal(toCalendarDate(beforeTransition), '2026-03-08')
    assert.equal(toCalendarDate(afterTransition), '2026-03-08')
  } finally {
    if (previousTimezone === undefined) delete process.env.TZ
    else process.env.TZ = previousTimezone
  }
})

test('calendarDaysBetween counts calendar days across a daylight-saving transition', () => {
  const previousTimezone = process.env.TZ
  process.env.TZ = 'America/Los_Angeles'

  try {
    assert.equal(calendarDaysBetween('2026-10-31', '2026-11-02'), 2)
  } finally {
    if (previousTimezone === undefined) delete process.env.TZ
    else process.env.TZ = previousTimezone
  }
})
