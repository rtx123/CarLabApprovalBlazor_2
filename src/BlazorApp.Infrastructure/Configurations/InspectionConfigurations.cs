using BlazorApp.Domain.Entities;
using BlazorApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BlazorApp.Infrastructure.Configurations;

public class InspectionItemConfig : IEntityTypeConfiguration<InspectionItem>
{
    public void Configure(EntityTypeBuilder<InspectionItem> b)
    {
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.NameAr).HasMaxLength(200);
        b.Property(x => x.NameEn).HasMaxLength(200);
        b.HasIndex(x => new { x.Section, x.SortOrder });

        // The legacy lab checklist. Ids are stable: 1xx inside, 2xx warning lamps, 3xx outside,
        // 4xx lights, 5xx exhaust gases, 6xx tyre speed ratings.
        var items = new List<InspectionItem>();
        void Add(InspectionSection s, int id, string ar, string en, bool signals = false, VehicleCategory? cat = null) =>
            items.Add(new InspectionItem { Id = id, Section = s, SortOrder = id % 100, NameAr = ar, NameEn = en, HasSignalModes = signals, AppliesTo = cat });

        const InspectionSection In = InspectionSection.Inside;
        Add(In, 101, "نظام المقود في الجهة اليسرى وغير معدّل", "Steering on the left, unmodified");
        Add(In, 102, "الحماية ضد السرقة (إلزامية من موديل 2001 فما بعد)", "Anti-theft protection (mandatory from 2001 models)");
        Add(In, 103, "مرآة الرؤية الخلفية", "Rear-view mirror");
        Add(In, 104, "المنبّه", "Horn");
        Add(In, 105, "كابح الطوارئ", "Emergency brake");
        Add(In, 106, "المقاعد الأمامية ووسائد الرأس", "Front seats and head restraints");
        Add(In, 107, "أحزمة الأمان: ثلاثية للأمامية، ثنائية أو ثلاثية للبقية", "Seat belts: 3-point front, 2- or 3-point others");
        Add(In, 108, "وسائل الأمان والسلامة والوسائد الهوائية", "Safety equipment and airbags");
        Add(In, 109, "طفاية حريق", "Fire extinguisher");
        Add(In, 110, "عداد السرعة (كم/ساعة)", "Speedometer (km/h)");
        Add(In, 111, "نوع الوقود: ديزل / بنزين خالٍ من الرصاص", "Fuel type: diesel / unleaded petrol");
        Add(In, 112, "نوع تبريد المحرك", "Engine cooling type");
        Add(In, 113, "البطارية: تحذير باللغة الإنجليزية", "Battery: English warning label");
        Add(In, 114, "عمود قيادة ماص للصدمات", "Energy-absorbing steering column");
        Add(In, 115, "نظام التعليق والتوجيه (الأمامي)", "Suspension and steering (front)");
        Add(In, 116, "نظام التعليق والتوجيه (الخلفي)", "Suspension and steering (rear)");

        const InspectionSection Wl = InspectionSection.WarningLamps;
        Add(Wl, 201, "زيت الفرامل", "Brake fluid", signals: true);
        Add(Wl, 202, "فرامل الطوارئ", "Parking brake", signals: true);
        Add(Wl, 203, "زيت المحرك", "Engine oil", signals: true);
        Add(Wl, 204, "حزام الأمان", "Seat belt", signals: true);
        Add(Wl, 205, "الوسائد الهوائية", "Airbags", signals: true);

        const InspectionSection Out = InspectionSection.Outside;
        Add(Out, 301, "نظام الفرامل", "Brake system");
        Add(Out, 302, "مساحات الزجاج الأمامي", "Windscreen wipers");
        Add(Out, 303, "المرايا الجانبية (يمين ويسار)", "Side mirrors (left and right)");
        Add(Out, 304, "الزجاج الأمامي رقائقي", "Laminated windscreen");
        Add(Out, 305, "تظليل الأمامي والجانبي الأمامي بحد أعلى 30%", "Front and front-side tint, 30% max");
        Add(Out, 306, "تظليل الجانبي الخلفي والخلفي بحد أعلى 50%", "Rear-side and rear tint, 50% max");
        Add(Out, 307, "الإطارات والاحتياطي (المقلّص مقبول، سي مرفوض)", "Tyres incl. spare (space-saver accepted, C rejected)");
        Add(Out, 308, "الصدمات المعدنية مغطاة بالمطاط", "Metal bumpers covered with rubber");
        Add(Out, 309, "حالة الدهان", "Paint condition");
        Add(Out, 310, "حالة الهيكل", "Body condition");
        Add(Out, 311, "حالة الشاصي", "Chassis condition");

        const InspectionSection Li = InspectionSection.Lights;
        Add(Li, 401, "الضوء المنخفض", "Low beam");
        Add(Li, 402, "النور العالي", "High beam");
        Add(Li, 403, "نور الوقوف", "Parking light");
        Add(Li, 404, "تنبيه الرجوع للخلف", "Reversing light");
        Add(Li, 405, "إشارة الدوران", "Turn signals");
        Add(Li, 406, "إشارة الفرامل", "Brake light");
        Add(Li, 407, "إشارة التحذير", "Hazard lights");
        Add(Li, 408, "إضاءة لوحة الأرقام الخلفية", "Rear plate light");

        const InspectionSection Ex = InspectionSection.ExhaustGases;
        Add(Ex, 501, "أول أكسيد الكربون CO% (البنزين فقط)", "Carbon monoxide CO% (petrol only)");
        Add(Ex, 502, "الهيدروكربونات HC% (البنزين فقط)", "Hydrocarbons HC% (petrol only)");
        Add(Ex, 503, "تهريب الزيوت", "Oil leaks");

        const InspectionSection Ty = InspectionSection.TyreSpeedRating;
        Add(Ty, 601, "سيارات الركوب: لا تقل عن 180 كم/ساعة (S)", "Passenger cars: at least 180 km/h (S)", cat: VehicleCategory.Passenger);
        Add(Ty, 602, "الشاحنات الخفيفة: لا تقل عن 130 كم/ساعة (M)", "Light trucks: at least 130 km/h (M)", cat: VehicleCategory.LightTruck);
        Add(Ty, 603, "الشاحنات الثقيلة: لا تقل عن 110 كم/ساعة (K)", "Heavy trucks: at least 110 km/h (K)", cat: VehicleCategory.HeavyTruck);
        Add(Ty, 604, "الحافلات: لا تقل عن 130 كم/ساعة (M)", "Buses: at least 130 km/h (M)", cat: VehicleCategory.Bus);

        b.HasData(items);
    }
}

public class InspectionResultConfig : IEntityTypeConfiguration<InspectionResult>
{
    public void Configure(EntityTypeBuilder<InspectionResult> b)
    {
        b.HasKey(x => new { x.CarLabRequestId, x.InspectionItemId });
        b.HasOne(x => x.CarLabRequest).WithMany(x => x.Inspection).HasForeignKey(x => x.CarLabRequestId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.InspectionItem).WithMany().HasForeignKey(x => x.InspectionItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class InspectionResultHeaderConfig : IEntityTypeConfiguration<InspectionResultHeader>
{
    public void Configure(EntityTypeBuilder<InspectionResultHeader> b)
    {
        b.ToTable("InspectionResultHeaders");
        b.HasKey(x => x.CarLabRequestId);
        b.Property(x => x.ApplicationNo).HasMaxLength(30);
        b.Property(x => x.SadadBillNo).HasMaxLength(30);
        b.Property(x => x.OwnerName).HasMaxLength(250);
        b.Property(x => x.ChassisNo).HasMaxLength(30);
        b.Property(x => x.ColorName).HasMaxLength(50);
        b.Property(x => x.ConformityCarNo).HasMaxLength(30);
        b.Property(x => x.BrandName).HasMaxLength(100);
        b.Property(x => x.ModelName).HasMaxLength(100);
        b.Property(x => x.CarType).HasMaxLength(50);
        // Same one-to-one link as the database foreign key (no cascade).
        b.HasOne<CarLabRequest>().WithOne().HasForeignKey<InspectionResultHeader>(x => x.CarLabRequestId).OnDelete(DeleteBehavior.NoAction);
    }
}
