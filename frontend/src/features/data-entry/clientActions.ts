import type { DataEntryClientListItem } from './types/dataEntry';

// The API checks all associated rows and cases again when processing a deletion.
export function canRemoveClient(client: Pick<DataEntryClientListItem, 'caseId' | 'caseNumber' | 'batchStatus'>) {
  return !client.caseId && !client.caseNumber && client.batchStatus !== 'ACCEPTED' && client.batchStatus !== 'DISTRIBUTED';
}
