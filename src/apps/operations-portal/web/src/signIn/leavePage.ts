/** Goes to another address without adding a step to the Back button's history. */
export function leavePage(url: string) {
  window.location.replace(url)
}
