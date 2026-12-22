# Five example records

Made from the example games on laptop 2 with `qwen3.5:4b`. The Arabic is always from the templates.
A line marked **Ma'at** was replaced: under it is what the model had written, and why it was refused.

## Game 1: 3.8 s, 6 by the model, 0 replaced

| Written by | English | Arabic | Events |
|---|---|---|---|
| Model | Day 1. The word "water" passed from the stranger to Meryt. | يوم 1: ميريت اتعلمت كلمة «مية» من الغريب. | e1 |
| Model | Day 2. The word "water" passed from Meryt to Amennakht. | يوم 2: ميريت علّمت أمنخت كلمة «مية». | e4 |
| Model | Day 4. No grain came. | يوم 4: القمح ماجاش. | e7 |
| Model | Day 5. Meryt gave food to the tomb worker. The grain was two days late. | يوم 5: ميريت قسمت أكلها مع عامل المقابر. | e22 |
| Model | Day 9. The tomb worker put down his tools. He was the first to stop work. The grain was six days late. | يوم 9: عامل المقابر أول واحد ساب شغله. القمح متأخر 6 أيام. | e41 |
| Model | Day 10. Meryt and the water carrier put down their tools. Three of the five had stopped work. | يوم 10: ميريت والسقا سابوا شغلهم. بقوا 3 من 5 سايبين الشغل. | e41, e42, e44 |

## Game 3: 3.3 s, 4 by the model, 2 replaced

| Written by | English | Arabic | Events |
|---|---|---|---|
| Model | Day 1. The word "water" passed from the stranger to Meryt. | يوم 1: ميريت اتعلمت كلمة «مية» من الغريب. | e1 |
| Model | Day 2. The word "water" passed from Meryt to Amennakht. | يوم 2: ميريت علّمت أمنخت كلمة «مية». | e4 |
| **Ma’at**, template | Day 3. The grain did not come. | يوم 3: القمح ماجاش. | e7 |
| **Ma’at**, template | Day 3. Meryt shared her food with the tomb worker. | يوم 3: ميريت قسمت أكلها مع عامل المقابر. | e16 |
| Model | Day 7. The tomb worker put down his tools. He was the first to stop work. The grain was five days late. | يوم 7: عامل المقابر أول واحد ساب شغله. القمح متأخر 5 أيام. | e41 |
| Model | Day 8. Meryt and the water carrier put down their tools. Three of the five had stopped work. | يوم 8: ميريت والسقا سابوا شغلهم. بقوا 3 من 5 سايبين الشغل. | e41, e43, e45 |

- Refused for e7: Day 3. No grain came. The grain was one day late. Meryt shared her food with the tomb worker. **Why:** it is true, but it belongs to another line.
- Refused for e16: (nothing) **Why:** the model did not write this line.

## Game 8: 3.1 s, 6 by the model, 0 replaced

| Written by | English | Arabic | Events |
|---|---|---|---|
| Model | Day 1. The word "water" passed from the stranger to Meryt. | يوم 1: ميريت اتعلمت كلمة «مية» من الغريب. | e1 |
| Model | Day 2. The word "water" passed from Meryt to Amennakht. | يوم 2: ميريت علّمت أمنخت كلمة «مية». | e2 |
| Model | Day 5. No grain came. | يوم 5: القمح ماجاش. | e3 |
| Model | Day 6. The tomb worker borrowed grain from Meryt. | يوم 6: عامل المقابر استلف قمح من ميريت. | e4 |
| Model | Day 9. The tomb worker put down his tools. The grain was five days late. | يوم 9: عامل المقابر أول واحد ساب شغله. القمح متأخر 5 أيام. | e9 |
| Model | Day 14. Meryt and the water carrier laid down their tools. Three of the five had stopped work. | يوم 14: ميريت والسقا سابوا شغلهم. بقوا 3 من 5 سايبين الشغل. | e9, e13, e14 |

## Game 12: 3.0 s, 5 by the model, 1 replaced

| Written by | English | Arabic | Events |
|---|---|---|---|
| Model | Day 1. The word "water" passed from the stranger to Meryt. | يوم 1: ميريت اتعلمت كلمة «مية» من الغريب. | e1 |
| Model | Day 2. The word "water" passed from Meryt to Amennakht. | يوم 2: ميريت علّمت أمنخت كلمة «مية». | e2 |
| Model | Day 3. No grain came. | يوم 3: القمح ماجاش. | e3 |
| Model | Day 3. Meryt gave food to the tomb worker. | يوم 3: ميريت قسمت أكلها مع عامل المقابر. | e4 |
| **Ma’at**, template | Day 7. The tomb worker was the first to put down his tools. The grain was five days late. | يوم 7: عامل المقابر أول واحد ساب شغله. القمح متأخر 5 أيام. | e13 |
| Model | Day 12. Meryt and the water carrier put down their tools. | يوم 12: ميريت والسقا سابوا شغلهم. بقوا 3 من 5 سايبين الشغل. | e13, e16, e17 |

- Refused for e13: Day 7. The grain was five days late. **Why:** the line tells none of its events.

## Game 20: 3.1 s, 5 by the model, 1 replaced

| Written by | English | Arabic | Events |
|---|---|---|---|
| Model | Day 1. The word "water" passed from the stranger to Meryt. | يوم 1: ميريت اتعلمت كلمة «مية» من الغريب. | e1 |
| Model | Day 2. The word "water" passed from Meryt to Amennakht. | يوم 2: ميريت علّمت أمنخت كلمة «مية». | e2 |
| Model | Day 5. No grain came. | يوم 5: القمح ماجاش. | e3 |
| Model | Day 6. Meryt gave food to the tomb worker. | يوم 6: ميريت قسمت أكلها مع عامل المقابر. | e4 |
| Model | Day 10. The tomb worker was the first to stop work. The grain was six days late. | يوم 10: عامل المقابر أول واحد ساب شغله. القمح متأخر 6 أيام. | e12 |
| **Ma’at**, template | Day 15. Meryt and the water carrier stopped work. Three of the five had stopped work. | يوم 15: ميريت والسقا سابوا شغلهم. بقوا 3 من 5 سايبين الشغل. | e12, e15, e16 |

- Refused for e12, e15, e16: Day 15. Meryt and the water carrier put down their tools. Three of the five had stopped work. **Why:** the number is wrong: 3 of 5, and 2 are cited.
