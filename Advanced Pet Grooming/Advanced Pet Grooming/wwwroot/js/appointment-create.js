// @ts-nocheck

// 1. DOG GROOMING SERVICES (Priced by Size: S, M, L)
const dogPackages = [
    {
        name: "Dog Basic Grooming",
        desc: "Nail cut, paws trim, ear cleaning, sanitary trim, shower & dry, anal gland express & basic brush.",
        prices: { S: 115, M: 160, L: 210 }
    },
    {
        name: "Dog Full Grooming - Full Shave",
        desc: "Includes Dog Basic Grooming + full body shave.",
        prices: { S: 190, M: 230, L: 280 }
    },
    {
        name: "Dog Full Grooming - Lion Cut",
        desc: "Includes Dog Basic Grooming + Lion Cut style clip.",
        prices: { S: 200, M: 240, L: 310 }
    },
    {
        name: "Dog Full Grooming - Summer Cut",
        desc: "Includes Dog Basic Grooming + Summer Cut style clip.",
        prices: { S: 200, M: 250, L: 330 }
    },
    {
        name: "Dog Full Grooming - Hand Trim",
        desc: "Includes Dog Basic Grooming + full scissor hand trim.",
        prices: { S: 210, M: 260, L: 340 }
    }
];

const dogExtras = [
    { name: "Functioning Shampoo", price: 20, desc: "Medicated or coat-specific therapeutic wash." },
    { name: "Detick", price: 45, desc: "Gentle tick & flea removal bath treatment." },
    { name: "Deshedding", price: 50, desc: "Deep undercoat removal to reduce shedding." },
    { name: "Detangle", price: 50, desc: "Careful dematting and coat conditioning." }
];

// 2. CAT GROOMING SERVICES (Priced by Coat: Short Coat vs Long Coat)
const catPackages = [
    {
        name: "Cat Basic Grooming",
        desc: "Gentle bath, blow dry, brushing, nail trim, ear cleaning & sanitary trim.",
        prices: { "Short Coat": 120, "Long Coat": 140 }
    },
    {
        name: "Cat Full Grooming - Lion Cut",
        desc: "Includes Cat Basic Grooming + classic Lion Cut body trim.",
        prices: { "Short Coat": 180, "Long Coat": 200 }
    },
    {
        name: "Cat Full Grooming - Full Shave",
        desc: "Includes Cat Basic Grooming + smooth full-body shave trim.",
        prices: { "Short Coat": 180, "Long Coat": 200 }
    }
];

const catExtras = [
    { name: "Oatmeal Shampoo", price: 20, desc: "Soothing sensitive-skin oatmeal bath." },
    { name: "Degreasing Care", price: 30, desc: "Removes excess coat oil and stud tail buildup." },
    { name: "Deflea Treatment", price: 40, desc: "Safe feline flea cleansing & protection." },
    { name: "De-Shedding & Detangle", price: 45, desc: "Gentle mat removal and undercoat brush-out." }
];

// DOM References
const petSelect = document.getElementById("petSelect");
const petRequiredWarning = document.getElementById("petRequiredWarning");
const serviceSection = document.getElementById("serviceSelectionSection");
const catCoatBox = document.getElementById("catCoatSelectorBox");
const packageSelect = document.getElementById("packageSelectDropdown");
const packageDescText = document.getElementById("selectedPackageDesc");
const extrasContainer = document.getElementById("extrasContainer");
const hiddenPackageInput = document.getElementById("selectedServicePackageInput");
const tierBadge = document.getElementById("detectedTierBadge");
const menuFootnote = document.getElementById("menuFootnote");
const sidebarTotalDisplay = document.getElementById("sidebarTotalDisplay");

const dateInput = document.getElementById("appointmentDateInput");
const staffSelect = document.getElementById("staffSelect");
const slotContainer = document.getElementById("timeSlotContainer");
const hiddenSlotInput = document.getElementById("selectedTimeSlotInput");
const submitBtn = document.getElementById("btnSubmitBooking");

// Wizard Panels & Sidebar Pills
const stepPanels = [
    document.getElementById("wizardStep1"),
    document.getElementById("wizardStep2"),
    document.getElementById("wizardStep3")
];
const navPills = [
    document.getElementById("navStep1"),
    document.getElementById("navStep2"),
    document.getElementById("navStep3")
];

let currentStep = 1;
let selectedPackageName = "";
let selectedExtras = new Set();

function normalizeDogSize(rawSize) {
    if (!rawSize) return "M";
    const s = rawSize.trim().toUpperCase();
    if (s === "XS" || s === "S" || s === "SMALL") return "S";
    if (s === "L" || s === "XL" || s === "LARGE") return "L";
    return "M";
}

function isCatSpecies(rawSpecies) {
    return rawSpecies && rawSpecies.trim().toLowerCase() === "cat";
}

function getSelectedCatCoat() {
    const checked = document.querySelector('input[name="catCoatLength"]:checked');
    return checked ? checked.value : "Short Coat";
}

function getActiveMenu(isCat) {
    return isCat ? catPackages : dogPackages;
}

function hasSelectedPet() {
    return petSelect && petSelect.value !== "";
}

function redirectToPetSelection(customMessage) {
    goToStep(1);
    if (petRequiredWarning) {
        petRequiredWarning.textContent = customMessage || "Please select a pet first before choosing a grooming package or time slot.";
        petRequiredWarning.classList.remove("d-none");
    }
    if (petSelect) {
        petSelect.classList.add("is-invalid");
        petSelect.scrollIntoView({ behavior: "smooth", block: "center" });
        petSelect.focus();
    }
}

function goToStep(stepNumber) {
    // Guard: Cannot move to Step 2 or Step 3 without choosing a pet & service first
    if (stepNumber > 1) {
        if (!hasSelectedPet()) {
            redirectToPetSelection("Please select your pet first before continuing.");
            return;
        }
        if (!selectedPackageName) {
            if (petRequiredWarning) {
                petRequiredWarning.textContent = "Please choose a grooming package from the dropdown before continuing.";
                petRequiredWarning.classList.remove("d-none");
            }
            if (packageSelect) packageSelect.focus();
            return;
        }
    }

    currentStep = stepNumber;
    stepPanels.forEach((panel, idx) => {
        if (panel) panel.classList.toggle("d-none", idx + 1 !== stepNumber);
    });
    navPills.forEach((pill, idx) => {
        if (pill) pill.classList.toggle("active", idx + 1 === stepNumber);
    });
    updateSidebarSummaries();
}

function updateSidebarSummaries() {
    const sum1 = document.getElementById("summaryStep1");
    const icon1 = document.getElementById("iconStep1");
    const sum2 = document.getElementById("summaryStep2");
    const icon2 = document.getElementById("iconStep2");
    const sum3 = document.getElementById("summaryStep3");
    const icon3 = document.getElementById("iconStep3");

    // Step 1 summary
    if (hasSelectedPet() && selectedPackageName) {
        const petText = petSelect.options[petSelect.selectedIndex].text;
        sum1.textContent = `${petText} • ${selectedPackageName}`;
        sum1.classList.remove("d-none");
        navPills[0].classList.add("completed");
        icon1.textContent = "✓";
    } else {
        sum1.classList.add("d-none");
        navPills[0].classList.remove("completed");
        icon1.textContent = "1";
    }

    // Step 2 summary
    if (selectedExtras.size > 0) {
        sum2.textContent = `${selectedExtras.size} add-on(s) selected`;
        sum2.classList.remove("d-none");
        navPills[1].classList.add("completed");
        icon2.textContent = "✓";
    } else if (currentStep > 2) {
        sum2.textContent = "No add-ons";
        sum2.classList.remove("d-none");
        navPills[1].classList.add("completed");
        icon2.textContent = "✓";
    } else {
        sum2.classList.add("d-none");
        navPills[1].classList.remove("completed");
        icon2.textContent = "2";
    }

    // Step 3 summary
    if (dateInput && dateInput.value && hiddenSlotInput && hiddenSlotInput.value) {
        sum3.textContent = `${dateInput.value} (${hiddenSlotInput.value})`;
        sum3.classList.remove("d-none");
        navPills[2].classList.add("completed");
        icon3.textContent = "✓";
    } else {
        sum3.classList.add("d-none");
        navPills[2].classList.remove("completed");
        icon3.textContent = "3";
    }
}

function updateSubmitState() {
    const hasPet = hasSelectedPet();
    const hasPkg = hiddenPackageInput.value !== "";
    const hasSlot = hiddenSlotInput.value !== "";
    submitBtn.disabled = !(hasPet && hasPkg && hasSlot);
    updateSidebarSummaries();
}

function updateFormattedPackageValue(isCat, tierKey) {
    const activeMenu = getActiveMenu(isCat);
    const activeExtras = isCat ? catExtras : dogExtras;
    const pkgObj = activeMenu.find(p => p.name === selectedPackageName);

    if (!pkgObj) {
        hiddenPackageInput.value = "";
        sidebarTotalDisplay.textContent = "RM 0";
        return;
    }

    let total = pkgObj.prices[tierKey];
    const extrasList = [];
    activeExtras.forEach(ext => {
        if (selectedExtras.has(ext.name)) {
            total += ext.price;
            extrasList.push(ext.name);
        }
    });

    const tierLabel = isCat ? tierKey : `Size ${tierKey}`;
    const extrasText = extrasList.length > 0 ? ` + ${extrasList.join(", ")}` : "";
    let finalSummary = `${pkgObj.name} (${tierLabel})${extrasText} - RM ${total}`;

    if (finalSummary.length > 100) {
        finalSummary = `${pkgObj.name} (${tierLabel}) + ${extrasList.length} Extra(s) - RM ${total}`;
    }

    hiddenPackageInput.value = finalSummary;
    sidebarTotalDisplay.textContent = `RM ${total}`;
}

function renderExtras(isCat, tierKey) {
    const activeExtras = isCat ? catExtras : dogExtras;

    selectedExtras.forEach(name => {
        if (!activeExtras.some(e => e.name === name)) {
            selectedExtras.delete(name);
        }
    });

    extrasContainer.innerHTML = "";
    activeExtras.forEach(ext => {
        const isChecked = selectedExtras.has(ext.name);
        const card = document.createElement("div");
        card.className = `pg-addon-card d-flex justify-content-between align-items-center ${isChecked ? "selected" : ""}`;

        card.innerHTML = `
            <div>
                <div class="fw-bold pg-heading-brown">${ext.name}</div>
                <small class="text-muted">${ext.desc}</small>
            </div>
            <div class="d-flex align-items-center gap-3">
                <span class="pg-addon-price">+RM ${ext.price}</span>
                <input class="form-check-input fs-5 m-0" type="checkbox" ${isChecked ? "checked" : ""}>
            </div>
        `;

        card.addEventListener("click", (e) => {
            if (e.target.tagName !== "INPUT") {
                const cb = card.querySelector("input");
                cb.checked = !cb.checked;
            }
            if (selectedExtras.has(ext.name)) selectedExtras.delete(ext.name);
            else selectedExtras.add(ext.name);

            renderExtras(isCat, tierKey);
            updateFormattedPackageValue(isCat, tierKey);
            updateSubmitState();
        });

        extrasContainer.appendChild(card);
    });
}

function renderPackages() {
    const selectedOption = petSelect.options[petSelect.selectedIndex];
    const hasPet = selectedOption && selectedOption.value !== "";

    if (!hasPet) {
        serviceSection.classList.add("d-none");
        catCoatBox.classList.add("d-none");
        selectedPackageName = "";
        selectedExtras.clear();
        hiddenPackageInput.value = "";
        hiddenSlotInput.value = "";
        updateSubmitState();
        return;
    }

    if (petRequiredWarning) petRequiredWarning.classList.add("d-none");
    petSelect.classList.remove("is-invalid");
    serviceSection.classList.remove("d-none");

    const rawSpecies = selectedOption.getAttribute("data-species") || "Dog";
    const isCat = isCatSpecies(rawSpecies);

    catCoatBox.classList.toggle("d-none", !isCat);

    const tierKey = isCat
        ? getSelectedCatCoat()
        : normalizeDogSize(selectedOption.getAttribute("data-size"));

    if (isCat) {
        tierBadge.textContent = `Cat Services • ${tierKey}`;
        menuFootnote.textContent = "*Filtered for Cat grooming (Short Coat vs. Long Coat).";
    } else {
        tierBadge.textContent = `Dog Services • Size ${tierKey}`;
        menuFootnote.textContent = `*Filtered for Dog grooming matched to Size ${tierKey}.`;
    }

    const activeMenu = getActiveMenu(isCat);
    if (!activeMenu.some(p => p.name === selectedPackageName)) {
        selectedPackageName = "";
    }

    // Populate Categorized Dropdown (<optgroup>)
    packageSelect.innerHTML = `<option value="">-- Choose a Grooming Package --</option>`;
    const optGroup = document.createElement("optgroup");
    optGroup.label = isCat ? `Cat Grooming (${tierKey})` : `Dog Grooming (Size ${tierKey})`;

    activeMenu.forEach(pkg => {
        const price = pkg.prices[tierKey];
        const tierTag = isCat ? tierKey : `Size ${tierKey}`;
        const opt = document.createElement("option");
        opt.value = pkg.name;
        opt.textContent = `${pkg.name} — RM ${price} (${tierTag})`;
        if (selectedPackageName === pkg.name) opt.selected = true;
        optGroup.appendChild(opt);
    });
    packageSelect.appendChild(optGroup);

    const activePkg = activeMenu.find(p => p.name === selectedPackageName);
    packageDescText.textContent = activePkg ? activePkg.desc : "";

    renderExtras(isCat, tierKey);
    updateFormattedPackageValue(isCat, tierKey);
    updateSubmitState();
}

async function refreshGroomerAvailability() {
    const dateVal = dateInput?.value;
    const slotVal = hiddenSlotInput?.value;
    if (!staffSelect || !dateVal) return;

    Array.from(staffSelect.options).forEach(opt => {
        if (opt.value !== "0") {
            opt.disabled = false;
            opt.textContent = opt.dataset.name || opt.textContent.replace(" (Already Booked)", "");
        }
    });

    if (!slotVal) return;

    try {
        const res = await fetch(`/Appointment/GetBookedGroomers?date=${encodeURIComponent(dateVal)}&timeSlot=${encodeURIComponent(slotVal)}`);
        const bookedIds = await res.json();

        Array.from(staffSelect.options).forEach(opt => {
            const id = parseInt(opt.value, 10);
            if (id > 0 && bookedIds.includes(id)) {
                opt.disabled = true;
                opt.textContent = `${opt.dataset.name} (Already Booked)`;
                if (staffSelect.value === opt.value) {
                    staffSelect.value = "0";
                }
            }
        });
    } catch (err) {
        console.error("Failed to check groomer availability:", err);
    }
}

async function loadTimeSlots(selectedDate) {
    if (!selectedDate) return;
    slotContainer.innerHTML = "<div class='text-muted'>Checking slot availability...</div>";
    hiddenSlotInput.value = "";
    await refreshGroomerAvailability();
    updateSubmitState();

    const response = await fetch(`/Appointment/GetSlotAvailability?date=${encodeURIComponent(selectedDate)}`);
    const slots = await response.json();

    slotContainer.innerHTML = "";
    slots.forEach(slot => {
        const col = document.createElement("div");
        col.className = "col-md-4 col-sm-6";

        const isUnavailable = Boolean(slot.isFull || slot.isPassed);

        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = isUnavailable
            ? "btn w-100 text-start slot-card slot-card-full"
            : "btn w-100 text-start slot-card slot-card-available";

        btn.disabled = isUnavailable;

        let statusText = `${slot.remaining} of 5 slots left`;
        if (slot.isPassed) statusText = "Passed - Unavailable";
        else if (slot.isFull) statusText = "FULL (5/5) - Unavailable";

        btn.innerHTML = `
            <div class="fw-bold">${slot.timeSlot}</div>
            <small>${statusText}</small>
        `;

        if (!isUnavailable) {
            btn.addEventListener("click", async () => {
                if (!hasSelectedPet()) {
                    redirectToPetSelection("Please select your pet first before choosing a time slot.");
                    return;
                }
                document.querySelectorAll(".slot-card-available").forEach(b => b.classList.remove("slot-card-selected"));
                btn.classList.add("slot-card-selected");
                hiddenSlotInput.value = slot.timeSlot;
                await refreshGroomerAvailability();
                updateSubmitState();
            });
        }

        col.appendChild(btn);
        slotContainer.appendChild(col);
    });
}

// Event Listeners
petSelect.addEventListener("change", () => {
    renderPackages();
    if (hasSelectedPet() && dateInput && dateInput.value) {
        loadTimeSlots(dateInput.value);
    }
});

packageSelect.addEventListener("change", () => {
    selectedPackageName = packageSelect.value;
    if (petRequiredWarning) petRequiredWarning.classList.add("d-none");
    renderPackages();
});

document.querySelectorAll('input[name="catCoatLength"]').forEach(r => {
    r.addEventListener("change", renderPackages);
});

dateInput.addEventListener("change", () => {
    if (!hasSelectedPet()) {
        redirectToPetSelection();
        return;
    }
    loadTimeSlots(dateInput.value);
});

// Wizard Navigation Buttons & Sidebar Pills
document.getElementById("btnToStep2").addEventListener("click", () => goToStep(2));
document.getElementById("btnToStep3").addEventListener("click", () => goToStep(3));
document.getElementById("btnBackToStep1").addEventListener("click", () => goToStep(1));
document.getElementById("btnBackToStep1Bottom").addEventListener("click", () => goToStep(1));
document.getElementById("btnBackToStep2").addEventListener("click", () => goToStep(2));
document.getElementById("btnBackToStep2Bottom").addEventListener("click", () => goToStep(2));

navPills.forEach((pill, idx) => {
    if (pill) {
        pill.addEventListener("click", () => goToStep(idx + 1));
    }
});

// Initial load
renderPackages();
if (dateInput && dateInput.value) {
    loadTimeSlots(dateInput.value);
}

// Staff Walk-In Customer Search (DFD 3.1)
const btnSearch = document.getElementById("btnSearchCustomer");
if (btnSearch) {
    btnSearch.addEventListener("click", async () => {
        const q = document.getElementById("customerSearchInput").value;
        const res = await fetch(`/Appointment/SearchCustomerPets?query=${encodeURIComponent(q)}`);
        const customers = await res.json();
        const resultsDiv = document.getElementById("customerSearchResults");
        resultsDiv.innerHTML = "";

        customers.forEach(c => {
            const item = document.createElement("button");
            item.type = "button";
            item.className = "list-group-item list-group-item-action";
            item.textContent = `${c.name} (${c.phone}) — ${c.pets.length} pet(s)`;
            item.addEventListener("click", () => {
                document.getElementById("selectedCustomerId").value = c.customerId;
                const banner = document.getElementById("selectedCustomerBanner");
                banner.textContent = `Selected Customer: ${c.name} (${c.phone})`;
                banner.classList.remove("d-none");

                petSelect.innerHTML = "";
                if (c.pets.length === 0) {
                    const emptyOpt = document.createElement("option");
                    emptyOpt.value = "";
                    emptyOpt.textContent = "-- No pets registered for this customer --";
                    petSelect.appendChild(emptyOpt);
                } else {
                    const placeholderOpt = document.createElement("option");
                    placeholderOpt.value = "";
                    placeholderOpt.textContent = "-- Choose a Pet --";
                    petSelect.appendChild(placeholderOpt);

                    c.pets.forEach(p => {
                        const opt = document.createElement("option");
                        const pSpecies = p.petType || "Dog";
                        const pSize = normalizeDogSize(p.sizeCategory);
                        const isCat = isCatSpecies(pSpecies);

                        opt.value = p.petId;
                        opt.setAttribute("data-species", pSpecies);
                        opt.setAttribute("data-size", pSize);

                        if (p.isVaccinationExpired) {
                            opt.disabled = true;
                            opt.style.color = "#C3413D";
                            opt.style.backgroundColor = "#FDECEA";
                            opt.textContent = isCat
                                ? `${p.petName} (Cat) — Vaccination Expired (Cannot Book)`
                                : `${p.petName} (Dog - Size ${pSize}) — Vaccination Expired (Cannot Book)`;
                        } else {
                            opt.textContent = isCat
                                ? `${p.petName} (Cat)`
                                : `${p.petName} (Dog - Size ${pSize})`;
                        }
                        petSelect.appendChild(opt);
                    });
                }

                resultsDiv.innerHTML = "";
                renderPackages();
                if (hasSelectedPet() && dateInput && dateInput.value) {
                    loadTimeSlots(dateInput.value);
                }
            });
            resultsDiv.appendChild(item);
        });
    });
}