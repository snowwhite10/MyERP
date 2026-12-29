/**
 * 現金帳與對帳單列的來源單據顯示：有單號時顯示單號（BI 經擁有模組取得），沒有單號時顯示已翻譯的來源類型
 * （例如資金帳戶期初）；不認得的組合才退回模組／類型／ID，避免隱藏資料。
 */
const T = 'layout.statement.sourceTypes';

/** GL 來源（模組/類型）的翻譯 key。 */
const GL_SOURCE_TYPES: Readonly<Record<string, string>> = {
  'FI/CashOpening': `${T}.cashOpening`, 'FI/OtherPayment': `${T}.otherPayment`,
  'FI/OtherCollection': `${T}.otherCollection`, 'FI/PurchasePayment': `${T}.purchasePayment`,
  'FI/SalesCollection': `${T}.salesCollection`, 'FI/CollectionWriteOff': `${T}.collectionWriteOff`,
  'FI/PaymentWriteOff': `${T}.paymentWriteOff`, 'FI/PurchaseCredit': `${T}.purchaseCredit`,
  'SD/Invoice': `${T}.salesInvoice`, 'SD/Return': `${T}.salesReturn`, 'PUR/PurchaseInvoice': `${T}.purchaseInvoice`,
};

/** 對帳單列只有模組與異動種類；客戶與供應商的 FI 沖銷是不同單據。 */
const STATEMENT_SOURCE_TYPES: Readonly<Record<string, string>> = {
  'client-statement/SD/Charge': `${T}.salesInvoice`, 'client-statement/SD/Credit': `${T}.salesReturn`,
  'client-statement/FI/Allocation': `${T}.collectionWriteOff`,
  'supplier-statement/PUR/Charge': `${T}.purchaseInvoice`, 'supplier-statement/FI/Allocation': `${T}.paymentWriteOff`,
};

export function glSourceTypeKey(sourceModule: string, sourceType: string): string | null {
  return GL_SOURCE_TYPES[`${sourceModule}/${sourceType}`] ?? null;
}

export function statementSourceTypeKey(statement: string, sourceModule: string, movementKind: string): string | null {
  return STATEMENT_SOURCE_TYPES[`${statement}/${sourceModule}/${movementKind}`] ?? null;
}
