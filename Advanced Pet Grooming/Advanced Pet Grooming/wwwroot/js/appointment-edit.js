// @ts-nocheck

const editDateInput = document.getElementById("editDateInput");
const editSlotSelect = document.getElementById("editTimeSlotSelect");

async function refreshEditSlotLabels(selectedDate) {
    if (!selectedDate || !editSlotSelect) return;

    const initialDate = editSlotSelect.getAttribute("data-initial-date");
    const initialSlot = editSlotSelect.getAttribute("data-initial-slot");

    const res = await fetch(`/Appointment/GetSlotAvailability?date=${encodeURIComponent(selectedDate)}`);
    if (!res.ok) return;
    const slots = await res.json();

    Array.from(editSlotSelect.options).forEach(opt => {
        const match = slots.find(s => s.timeSlot === opt.value);
        if (!match) return;

        const isCurrentSlot = (selectedDate === initialDate && opt.value === initialSlot);
        const unavailable = (match.isFull || match.isPassed) && !isCurrentSlot;

        opt.disabled = unavailable;
        if (isCurrentSlot) {
            opt.text = `${opt.value} (Current)`;
        } else if (match.isPassed) {
            opt.text = `${opt.value} (Passed)`;
        } else if (match.isFull) {
            opt.text = `${opt.value} (Full 5/5)`;
        } else {
            opt.text = `${opt.value} (${match.remaining} left)`;
        }
    });

    // If the currently selected option became disabled after changing date, clear it
    if (editSlotSelect.selectedOptions[0]?.disabled) {
        editSlotSelect.value = "";
    }
}

if (editDateInput && editSlotSelect) {
    editDateInput.addEventListener("change", () => refreshEditSlotLabels(editDateInput.value));
    refreshEditSlotLabels(editDateInput.value);
}