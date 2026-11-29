const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { resolve } = require('node:path');
const ts = require('typescript');
const output = ts.transpileModule(readFileSync(resolve(__dirname, '../src/features/accounting/workspaceDates.ts'), 'utf8'), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText;
const dates = {}; new Function('exports', output)(dates);
test('historical dates, leap years and century rules', () => {
 for (const date of ['2019-01-01','2020-02-29','2024-02-29','2000-02-29','2100-12-31']) assert.equal(dates.validReportingDate(date),true,date);
 for (const date of ['2023-02-29','2100-02-29','2024-04-31','2024-13-01','2024-01-00','','31/12/2024']) assert.equal(dates.validReportingDate(date),false,date);
});
test('ranges allow one inclusive day and reject incomplete or reversed periods', () => {
 assert.equal(dates.validWorkspaceRange({from:'2024-02-29',to:'2024-02-29'}),true);
 for(const range of [{from:'',to:''},{from:'2024-01-01',to:''},{from:'2024-03-01',to:'2024-02-29'}]) assert.equal(dates.validWorkspaceRange(range),false);
});
test('month presets include final day and cross year boundary', () => {
 assert.deepEqual(dates.workspacePreset('month','2024-02-12'),{from:'2024-02-01',to:'2024-02-29'});
 assert.deepEqual(dates.workspacePreset('month','2023-02-12'),{from:'2023-02-01',to:'2023-02-28'});
 assert.deepEqual(dates.workspacePreset('previousMonth','2026-01-15'),{from:'2025-12-01',to:'2025-12-31'});
});
test('today and year presets retain calendar dates without UTC conversion', () => {
 assert.deepEqual(dates.workspacePreset('today','2024-02-29'),{from:'2024-02-29',to:'2024-02-29'});
 assert.deepEqual(dates.workspacePreset('year','2026-01-01'),{from:'2026-01-01',to:'2026-12-31'});
 assert.deepEqual(dates.workspacePreset('previousYear','2026-01-01'),{from:'2025-01-01',to:'2025-12-31'});
});
